using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace LGFirmwareExplorer.Services;

public sealed class MenuEmulationService : IDisposable
{
    private Process? _process;
    public bool IsRunning => _process is { HasExited: false };
    public long SessionId { get; private set; }
    public event Action<string,string,long,long>? Message;
    public event Action<byte[],int,int,long>? Frame;

    public void Start(string root)
    {
        Stop();
        var sessionId=++SessionId;
        var script=Path.Combine(AppContext.BaseDirectory,"Emulation","menu_runner.py");
        if (!File.Exists(script)) throw new FileNotFoundException("Le moteur expérimental est absent.",script);
        var known=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Python","Python311","python.exe");
        var start=new ProcessStartInfo(File.Exists(known)?known:"python.exe")
        { UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8 };
        start.ArgumentList.Add("-u");start.ArgumentList.Add(script);
        start.Environment["PYTHONIOENCODING"]="utf-8";
        var process=new Process{StartInfo=start,EnableRaisingEvents=true};
        process.OutputDataReceived+=(_,e)=>
        {
            if(e.Data is null||!ReferenceEquals(_process,process))return;
            try
            {
                using var json=JsonDocument.Parse(e.Data);var node=json.RootElement;
                var kind=node.GetProperty("kind").GetString()??"trace";
                if(kind=="frame") {Frame?.Invoke(Convert.FromBase64String(node.GetProperty("pixels").GetString()!),node.GetProperty("width").GetInt32(),node.GetProperty("height").GetInt32(),sessionId);return;}
                var message=node.TryGetProperty("message",out var text)?text.GetString()??"":"";
                long count=node.TryGetProperty("instructions",out var value)?value.GetInt64():0;
                Message?.Invoke(kind,message,count,sessionId);
            }
            catch(Exception ex){Message?.Invoke("error","Message du moteur invalide : "+ex.Message,0,sessionId);}
        };
        process.ErrorDataReceived+=(_,e)=>{if(e.Data is not null&&ReferenceEquals(_process,process))Message?.Invoke("error",e.Data,0,sessionId);};
        process.Exited+=(_,_)=>{if(ReferenceEquals(_process,process))Message?.Invoke("stopped","Moteur fermé.",0,sessionId);};
        _process=process;
        if(!process.Start())throw new InvalidOperationException("Impossible de démarrer le moteur MIPS.");
        process.BeginOutputReadLine();process.BeginErrorReadLine();
        Send(new{command="start",root});
    }
    private void Send(object value)
    {
        if(!IsRunning)throw new InvalidOperationException("Démarrez une session avant d’utiliser la télécommande.");
        _process!.StandardInput.WriteLine(JsonSerializer.Serialize(value));_process.StandardInput.Flush();
    }
    public void Key(int code,string label)=>Send(new{command="key",code,label});
    public void Stop()
    {
        var process=_process;_process=null;
        if(process is null)return;
        try{if(!process.HasExited){process.StandardInput.WriteLine("{\"command\":\"stop\"}");process.StandardInput.Flush();process.StandardInput.Close();if(!process.WaitForExit(1000))process.Kill(true);}}catch{}
        process.Dispose();
    }
    public void Dispose()=>Stop();
}
