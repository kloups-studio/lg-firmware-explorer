"""Local MIPS execution experiment. No host syscalls are forwarded to firmware.
Unicorn executes extracted instructions in memory. No firmware files are written.
"""
import base64, hashlib, json, queue, struct, sys, threading, time
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent/'runtime'))
from unicorn import Uc, UcError, UC_ARCH_MIPS, UC_MODE_MIPS32, UC_MODE_LITTLE_ENDIAN, UC_HOOK_INTR, UC_HOOK_MEM_INVALID, UC_HOOK_CODE, UC_HOOK_MEM_WRITE
from unicorn.mips_const import *
commands=queue.Queue()
def emit(kind,**data):
 print(json.dumps(dict(kind=kind,**data)),flush=True)
def reader():
 for line in sys.stdin:
  try:commands.put(json.loads(line))
  except Exception:pass
 commands.put({'command':'stop'})
REGS=[UC_MIPS_REG_A0,UC_MIPS_REG_A1,UC_MIPS_REG_A2,UC_MIPS_REG_A3]
class Machine:
 def __init__(self,root):
  self.root=Path(root).resolve();paths=list(self.root.rglob('RELEASE'))
  if len(paths)!=1:raise ValueError('Une seule application RELEASE doit être présente dans le dossier choisi.')
  self.path=paths[0];data=self.path.read_bytes()
  if data[:6]!=b'\x7fELF\x01\x01' or struct.unpack_from('<H',data,18)[0]!=8:raise ValueError('RELEASE doit être un ELF32 MIPS little endian.')
  self.uc=Uc(UC_ARCH_MIPS,UC_MODE_MIPS32|UC_MODE_LITTLE_ENDIAN);self.mapped=set();self.running=False;self.blocked=False;self.done=False;self.counter=0;self.fd={};self.heap=0x30000000;self.limit=30_000_000;self.rlimits={};self.frame_addr=None;self.last_frame=0;self.error=None;self.current='Chargement';self.names={};self.key_func=None;self.menu_input_ready=False;self.has_frame=False;self.ui_entry_seen=False
  self.entry=struct.unpack_from('<I',data,24)[0];po=struct.unpack_from('<I',data,28)[0];ps,pn=struct.unpack_from('<HH',data,42)
  for i in range(pn):
   t,o,v,pa,fs,ms,flags,align=struct.unpack_from('<8I',data,po+i*ps)
   if t==1:
    self.map(v,ms);self.uc.mem_write(v,data[o:o+fs])
  self.map(0x7E000000,0x200000);sp=0x7E1FF000;argv=sp+0x100
  self.uc.mem_write(argv,b'/RELEASE\0')
  # Linux initial stack: argc, argv, envp and a minimal auxiliary vector.
  stack=[1,argv,0,0,6,4096,9,self.entry,11,1000,12,1000,13,1000,14,1000,0,0]
  self.uc.mem_write(sp,struct.pack('<'+'I'*len(stack),*stack));self.uc.reg_write(UC_MIPS_REG_SP,sp)
  self.uc.reg_write(UC_MIPS_REG_PC,self.entry);self.uc.reg_write(UC_MIPS_REG_T9,self.entry)
  self.load_symbols()
  self.uc.hook_add(UC_HOOK_INTR,self.syscall)
  self.uc.hook_add(UC_HOOK_MEM_INVALID,self.invalid)
  self.uc.hook_add(UC_HOOK_CODE,self.trace)
  self.last_frame_hash=None
  emit('loaded',message='RELEASE chargé en mémoire. Exécution MIPS locale, firmware inchangé.',sha256=hashlib.sha256(data).hexdigest())
 def map(self,a,n):
  if n<0 or n>128*1024*1024 or a<0 or a+n>0x80000000:raise ValueError('Zone mémoire non prise en charge.')
  pending=[p for p in range(a&~4095,(a+n+4095)&~4095,4096) if p not in self.mapped]
  if not pending:return
  start=last=pending[0]
  for page in pending[1:]+[None]:
   if page is None or page!=last+4096:
    self.uc.mem_map(start,last-start+4096)
    if page is None:break
    start=page
   last=page
  self.mapped.update(pending)
 def load_symbols(self):
  paths=list(self.root.rglob('RELEASE.sym'))
  if len(paths)!=1:return
  s=paths[0].read_bytes()
  if len(s)<20:return
  magic,_,size,n,tail=struct.unpack_from('<5I',s)
  if magic!=0xB12791EE or n>500000 or 20+12*n+8>len(s):return
  p=20+12*n;h=struct.unpack_from('<I',s,p)[0];p+=4
  if h==2:p+=4*((n+1)&~1)
  elif h!=0:return
  hd=struct.unpack_from('<I',s,p)[0];p+=4
  if hd==1:
   nd,ds=struct.unpack_from('<II',s,p);p+=8+8*nd+ds
  else:p-=4
  for i in range(n):
   a,b,o=struct.unpack_from('<III',s,20+12*i);end=s.find(b'\0',p+o)
   if end<0:continue
   name=s[p+o:end].decode('ascii','replace')
   if name.startswith(('UI_MAIN_','MAIN_Start','GsDeliver','GsCheck','GdOpen','GrOpen')) or name in ('GrMainLoop','GsSelect'):self.names[a]=name
   if name=='UI_MAIN_SendKeyToUI':self.key_func=a
 def frame(self):
  # Do not hook memory writes: Unicorn 2.1.4 corrupts MIPS delay-slot
  # control flow with UC_HOOK_MEM_WRITE. Compare snapshots instead.
  if self.frame_addr is None or time.monotonic()-self.last_frame<0.75:return
  self.last_frame=time.monotonic();raw=bytes(self.uc.mem_read(self.frame_addr,1366*768*2))
  digest=hashlib.sha256(raw).digest()
  if self.last_frame_hash==digest:return
  self.last_frame_hash=digest;pixels=bytearray()
  for (v,) in struct.iter_unpack('<H',raw):pixels.extend(((v&31)*255//31,((v>>5)&31)*255//31,((v>>10)&31)*255//31,255))
  self.has_frame=True
  emit('frame',width=1366,height=768,pixels=base64.b64encode(pixels).decode('ascii'))
  self.refresh_input_state()
 def refresh_input_state(self):
  if not self.menu_input_ready and self.ui_entry_seen and self.has_frame and self.key_func:
   self.menu_input_ready=True
   emit('input_ready',message='Affichage et boucle d’événements LG atteints. La réaction aux touches reste à vérifier.')
 def trace(self,uc,address,size,data):
  self.counter+=1
  if self.counter>=self.limit:self.fail('Limite de 30 millions d’instructions atteinte. Le menu n’est pas validé.');return
  name=self.names.get(address)
  if name in ('UI_MAIN_StartTask','GrMainLoop','GsSelect'):
   self.ui_entry_seen=True;self.refresh_input_state()
  if name and name!=self.current:
   self.current=name;emit('trace',message=name,address=f'0x{address:08X}')
 def fail(self,message):
  self.blocked=True;self.error=message;self.uc.emu_stop()
 def invalid(self,uc,access,address,size,value,data):
  self.fail(f'Accès mémoire non fourni : 0x{address:08X}. Un service matériel ou une initialisation manque.');return False
 def result(self,v,error=False):
  self.uc.reg_write(UC_MIPS_REG_V0,v&0xffffffff);self.uc.reg_write(UC_MIPS_REG_A3,1 if error else 0)
 def string(self,a):
  result=bytearray()
  for i in range(4096):
   c=bytes(self.uc.mem_read(a+i,1))
   if c==b'\0':return result.decode('utf-8','replace')
   result+=c
  raise ValueError('Chemin trop long.')
 def syscall(self,uc,number,data):
  # MIPS Linux O32. Only explicitly implemented virtual services are permitted.
  n=uc.reg_read(UC_MIPS_REG_V0);a=[uc.reg_read(r) for r in REGS]
  try:
   if n in (4001,4246):self.done=True;uc.emu_stop();emit('ended',message=f'Le programme LG s’est terminé (code {a[0]}).');return
   if n==4004:
    if a[0] in (1,2):emit('trace',message=bytes(uc.mem_read(a[1],min(a[2],4096))).decode('utf-8','replace'));self.result(a[2]);return
    self.result(9,True);return
   if n==4005:
    name=self.string(a[0]);emit('trace',message='Ouverture demandée : '+name)
    if a[1]&3:self.fail('Écriture demandée par LG : '+name+'. Aucune écriture firmware n’est autorisée.');return
    if name=='/dev/fb0':fd=100;self.fd[fd]=('framebuffer',None,0);self.result(fd);return
    if name.startswith('/dev/') or name.startswith('/proc/') or name.startswith('/sys/'):
     self.fail('Périphérique non implémenté : '+name);return
    relative=name.lstrip('/').replace('\\','/');candidate=(self.path.parent/relative).resolve()
    if not candidate.is_relative_to(self.root):self.result(2,True);return
    if not candidate.is_file():
     matches=list(self.root.rglob(Path(relative).name));candidate=matches[0] if len(matches)==1 else candidate
    if not candidate.is_file():self.result(2,True);return
    candidate=candidate.resolve()
    if not candidate.is_relative_to(self.root):self.result(13,True);return
    if candidate.stat().st_size>128*1024*1024:self.result(27,True);return
    fd=max([2]+list(self.fd))+1;self.fd[fd]=('file',candidate.read_bytes(),0);self.result(fd);return
   if n==4003:
    item=self.fd.get(a[0])
    if not item or item[0]!='file':self.result(9,True);return
    kind,content,pos=item;chunk=content[pos:pos+min(a[2],4*1024*1024)];uc.mem_write(a[1],chunk);self.fd[a[0]]=(kind,content,pos+len(chunk));self.result(len(chunk));return
   if n==4006:self.fd.pop(a[0],None);self.result(0);return
   if n==4019:
    item=self.fd.get(a[0]);
    if not item or item[0]!='file':self.result(9,True);return
    kind,content,pos=item;delta=struct.unpack('<i',struct.pack('<I',a[1]))[0];pos=(0 if a[2]==0 else pos if a[2]==1 else len(content))+delta
    if pos<0:self.result(22,True);return
    self.fd[a[0]]=(kind,content,pos);self.result(pos);return
   if n==4045:
    if a[0]:self.map(0x30000000,max(4096,a[0]-0x30000000));self.heap=a[0]
    self.result(self.heap);return
   if n in (4090,4210):
    length=a[1];addr=a[0] or ((self.heap+4095)&~4095);self.map(addr,length);self.heap=max(self.heap,addr+length)
    fd=struct.unpack('<I',bytes(uc.mem_read(uc.reg_read(UC_MIPS_REG_SP)+16,4)))[0]
    if fd==100:
     if length<1366*768*2:self.fail('Mémoire vidéo demandée trop petite pour le profil expérimental.');return
     self.frame_addr=addr;self.last_frame_hash=hashlib.sha256(bytes(uc.mem_read(addr,1366*768*2))).digest();emit('trace',message='Mémoire vidéo virtuelle reliée ; attente d’un dessin du programme LG.')
    self.result(addr);return
   if n in (4091,4125):self.result(0);return
   if n in (4020,4222):self.result(1);return
   if n in (4024,4047,4049,4050,4199,4200,4201,4202):self.result(1000);return
   if n==4075:
    soft,hard=struct.unpack('<II',bytes(uc.mem_read(a[1],8)))
    if soft>hard:self.result(22,True);return
    ceiling=2*1024*1024 if a[0]==3 else 256*1024*1024
    if hard>ceiling:self.result(1,True);return
    self.rlimits[a[0]]=(soft,hard);self.result(0);return
   if n in (4076,4191):
    limit=2*1024*1024 if a[0]==3 else 1024 if a[0]==7 else 256*1024*1024 if a[0]==9 else 0x7fffffff
    uc.mem_write(a[1],struct.pack('<II',*self.rlimits.get(a[0],(limit,limit))));self.result(0);return
   if n==4122:
    values=['Linux','lg-experiment','2.6.26','virtual MIPS environment','mips','local']
    uc.mem_write(a[0],b''.join(v.encode('ascii').ljust(65,b'\0') for v in values));self.result(0);return
   if n==4195:
    if a[2]:uc.mem_write(a[2],bytes(min(a[3],128)))
    self.result(0);return
   if n==4194:
    if a[2]:uc.mem_write(a[2],bytes(32))
    self.result(0);return
   if n==4078:uc.mem_write(a[0],struct.pack('<II',int(time.time()),0));self.result(0);return
   if n==4263:uc.mem_write(a[1],struct.pack('<II',int(time.time()),0));self.result(0);return
   if n==4166:self.result(0);return
   if n==4054 and a[0] in (0,1,2):self.result(25,True);return
   if n==4054 and a[0]==100:
    if a[1]==0x4600:
     info=bytearray(160);struct.pack_into('<7I',info,0,1366,768,1366,768,0,0,16)
     struct.pack_into('<III',info,32,10,5,0);struct.pack_into('<III',info,44,5,5,0);struct.pack_into('<III',info,56,0,5,0)
     uc.mem_write(a[2],bytes(info));self.result(0);return
    self.fail(f'Commande d’affichage non implémentée : 0x{a[1]:X}');return
   self.fail(f'Service Linux/MStar non implémenté : appel {n}, PC 0x{uc.reg_read(UC_MIPS_REG_PC):08X}. Le démarrage n’est pas abouti.')
  except Exception as e:self.fail(str(e))
 def key(self,code,label):
  if self.blocked or self.done or not self.menu_input_ready or not self.key_func:emit('key',message=label+' : non transmis, affichage et entrée LG non initialisés.');return
  saved=self.uc.context_save();sentinel=0x2FFF0000;self.map(sentinel,4096)
  self.uc.reg_write(UC_MIPS_REG_A0,code);self.uc.reg_write(UC_MIPS_REG_A1,0);self.uc.reg_write(UC_MIPS_REG_T9,self.key_func);self.uc.reg_write(UC_MIPS_REG_RA,sentinel)
  try:
   self.uc.emu_start(self.key_func,sentinel,count=100000)
   returned=self.uc.reg_read(UC_MIPS_REG_PC)==sentinel
   emit('key',message=f'{label} (0x{code:02X}) : '+('appel LG effectué ; réaction du menu non confirmée.' if returned else 'traitement LG incomplet.'))
  except UcError as e:self.fail('Traitement de touche interrompu : '+str(e))
  finally:self.uc.context_restore(saved)
  if self.blocked:emit('blocked',message=self.error,instructions=self.counter)
 def step(self):
  if self.blocked or self.done:return
  try:self.uc.emu_start(self.uc.reg_read(UC_MIPS_REG_PC),0,count=25000)
  except UcError as e:
   if not self.blocked:self.fail('Exécution MIPS interrompue : '+str(e))
  if not self.blocked:self.frame()
  if self.blocked:emit('blocked',message=self.error,instructions=self.counter)
  elif self.counter%250000==0:emit('progress',message=f'{self.counter:,} instructions exécutées ; aucun menu validé.',instructions=self.counter)
def main():
 machine=None
 emit('ready',message='Moteur MIPS prêt.')
 while True:
  try:cmd=commands.get(timeout=0.01 if machine and not machine.blocked and not machine.done else 0.2)
  except queue.Empty:
   if machine:machine.step()
   continue
  try:
   action=cmd.get('command')
   if action=='stop':emit('stopped',message='Session arrêtée.');break
   if action=='start':machine=None;machine=Machine(cmd['root']);emit('running',message='Exécution du programme original. Recherche du démarrage des menus…')
   elif action=='key' and machine:machine.key(int(cmd['code']),cmd['label'])
  except Exception as e:emit('blocked',message=str(e))

if __name__=="__main__":
 threading.Thread(target=reader,daemon=True).start()
 main()
