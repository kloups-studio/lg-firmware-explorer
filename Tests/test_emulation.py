"""Focused engine tests. Requires the user's local extraction; no firmware output."""
import base64, hashlib, importlib.util, json, os, queue, struct, subprocess, sys, threading, time, unittest
from pathlib import Path
if len(sys.argv)<3:raise SystemExit('Usage: python test_emulation.py EXTRACTION UNICORN_RUNTIME')
ROOT=Path(sys.argv[1]).resolve();RUNTIME=Path(sys.argv[2]).resolve();sys.argv=sys.argv[:1]
sys.path.insert(0,str(RUNTIME));SCRIPT=Path(__file__).resolve().parents[1]/'Emulation'/'menu_runner.py'
spec=importlib.util.spec_from_file_location('lg_menu',SCRIPT);mod=importlib.util.module_from_spec(spec);spec.loader.exec_module(mod)
EVENTS=[];mod.emit=lambda kind,**data:EVENTS.append(dict(kind=kind,**data))
class EngineChecks(unittest.TestCase):
 @classmethod
 def setUpClass(cls):
  cls.before=hashlib.sha256(next(ROOT.rglob('RELEASE')).read_bytes()).digest()
 def setUp(self):EVENTS.clear();self.m=mod.Machine(ROOT)
 @classmethod
 def tearDownClass(cls):
  assert cls.before==hashlib.sha256(next(ROOT.rglob('RELEASE')).read_bytes()).digest()
 def call(self,n,args):
  self.m.uc.reg_write(mod.UC_MIPS_REG_V0,n)
  for r,v in zip(mod.REGS,args):self.m.uc.reg_write(r,v)
  self.m.syscall(self.m.uc,17,None)
  return self.m.uc.reg_read(mod.UC_MIPS_REG_V0),self.m.uc.reg_read(mod.UC_MIPS_REG_A3)
 def test_mips_delay_slot_store(self):
  # Regression: memory-write observation must not corrupt the branch's target.
  u=self.m.uc;u.mem_write(0x7E100000,struct.pack('<7I',0x3c087e11,0x24040000,0x24070002,0x24840001,0x1487fffe,0xa1000000,0))
  u.emu_start(0x7E100000,0x7E100018,count=30)
  self.assertEqual(u.reg_read(mod.UC_MIPS_REG_A0),2)
  self.assertEqual(u.reg_read(mod.UC_MIPS_REG_PC),0x7E100018)
 def test_mapping_preserves_existing_pages(self):
  self.m.map(0x31000000,4096);self.m.uc.mem_write(0x31000000,b'keep')
  self.m.map(0x31000000,8192);self.assertEqual(bytes(self.m.uc.mem_read(0x31000000,4)),b'keep')
  with self.assertRaises(ValueError):self.m.map(0x80000000,4096)
 def test_terminal_is_not_a_tty(self):self.assertEqual(self.call(4054,[0,0x540D,0x7E100000,0]),(25,1));self.assertFalse(self.m.blocked)
 def test_limits_are_virtual_and_consistent(self):
  ptr=0x7E100000;self.assertEqual(self.call(4076,[3,ptr]),(0,0));self.assertEqual(struct.unpack('<II',bytes(self.m.uc.mem_read(ptr,8))),(2097152,2097152))
  self.m.uc.mem_write(ptr,struct.pack('<II',1048576,2097152));self.assertEqual(self.call(4075,[3,ptr]),(0,0));self.call(4076,[3,ptr]);self.assertEqual(struct.unpack('<II',bytes(self.m.uc.mem_read(ptr,8))),(1048576,2097152))
 def test_keys_are_rejected_before_ui_is_ready(self):
  self.m.key(0x43,'Menu');self.assertEqual(EVENTS[-1]['kind'],'key');self.assertIn('non transmis',EVENTS[-1]['message']);self.assertEqual(self.m.counter,0)
 def test_input_needs_both_frame_and_native_event_loop(self):
  self.assertIsNotNone(self.m.key_func);self.m.ui_entry_seen=True;self.m.refresh_input_state();self.assertFalse(self.m.menu_input_ready)
  self.m.has_frame=True;self.m.refresh_input_state();self.assertTrue(self.m.menu_input_ready);self.assertEqual(EVENTS[-1]['kind'],'input_ready')
 def test_frame_snapshot_detects_changes_without_hooks(self):
  addr=0x32000000;self.m.map(addr,1366*768*2);self.m.frame_addr=addr;self.m.last_frame_hash=hashlib.sha256(bytes(1366*768*2)).digest()
  self.m.frame();self.assertFalse(any(e['kind']=='frame' for e in EVENTS));self.m.uc.mem_write(addr,b'\x00\x7c');self.m.last_frame=0;self.m.frame()
  frame=EVENTS[-1];self.assertEqual(frame['kind'],'frame');pixels=base64.b64decode(frame['pixels']);self.assertEqual(pixels[:4],bytes([0,0,255,255]));self.assertEqual(len(pixels),1366*768*4)
 def test_firmware_write_request_is_blocked(self):
  self.m.uc.mem_write(0x7E100000,b'/RELEASE\0');self.call(4005,[0x7E100000,1,0]);self.assertTrue(self.m.blocked);self.assertIn('criture',self.m.error)
 def test_parent_traversal_is_denied(self):
  self.m.uc.mem_write(0x7E100000,b'../../../../outside-secret\0');self.assertEqual(self.call(4005,[0x7E100000,0,0]),(2,1))
 def test_native_start_reaches_real_hardware_dependency(self):
  for _ in range(4):
   self.m.step()
   if self.m.blocked or self.m.done:break
  self.assertTrue(self.m.blocked);self.assertIn('/proc/mtd',self.m.error);self.assertGreater(self.m.counter,4756);self.assertFalse(self.m.has_frame);self.assertFalse(self.m.menu_input_ready)
 def test_utf8_messages(self):
  self.assertFalse(any(x in SCRIPT.read_text(encoding='utf-8') for x in ('Ã','â€','Â')))
 def test_process_protocol_stop_and_restart(self):
  # Two actual independent helper sessions, without running Windows/native I/O.
  for attempt in range(2):
   env=dict(os.environ,PYTHONIOENCODING='utf-8',PYTHONPATH=str(RUNTIME))
   process=subprocess.Popen([sys.executable,'-u',str(SCRIPT)],stdin=subprocess.PIPE,stdout=subprocess.PIPE,stderr=subprocess.PIPE,text=True,encoding='utf-8',env=env)
   received=queue.Queue()
   def read_stream():
    for line in process.stdout:received.put(json.loads(line))
   worker=threading.Thread(target=read_stream,daemon=True);worker.start()
   try:
    self.assertEqual(received.get(timeout=5)['kind'],'ready');process.stdin.write(json.dumps({'command':'start','root':str(ROOT)})+'\n');process.stdin.flush()
    messages=[];deadline=time.monotonic()+8
    while time.monotonic()<deadline:
     event=received.get(timeout=max(.1,deadline-time.monotonic()));messages.append(event)
     if event['kind']=='blocked':break
    self.assertEqual(messages[-1]['kind'],'blocked');self.assertIn('/proc/mtd',messages[-1]['message']);self.assertTrue(any(e['kind']=='loaded' for e in messages))
    process.stdin.write('{"command":"stop"}\n');process.stdin.flush();process.stdin.close();self.assertEqual(process.wait(timeout=5),0)
   finally:
    if process.poll() is None:process.kill();process.wait()
    worker.join(timeout=1);process.stdout.close();self.assertEqual(process.stderr.read(),'');process.stderr.close()
if __name__=='__main__':unittest.main(verbosity=2)
