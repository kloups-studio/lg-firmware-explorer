using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LGFirmwareExplorer.Services;
using Microsoft.Win32;

namespace LGFirmwareExplorer;

public partial class MainWindow
{
    private readonly MenuEmulationService _menuSession=new();
    private string? _menuRoot;
    private bool _menuActive;
    private bool _menuFailed;
    private void InitializeEmulation()
    {
        _menuSession.Message+=(kind,message,count,sessionId)=>Dispatcher.BeginInvoke(new Action(()=>
        {
            if(sessionId!=_menuSession.SessionId)return;
            if(EmulationLog.Text.Length>60000)EmulationLog.Clear();
            EmulationLog.AppendText(message+Environment.NewLine);EmulationLog.ScrollToEnd();
            if(count>0)EmulationCounter.Text=$"{count:N0} instructions exécutées";
            if(kind is "running" or "loaded") {EmulationState.Text="Démarrage expérimental";EmulationHint.Text=message;}
            if(kind is "blocked" or "error")
            {EmulationState.Text="Démarrage incomplet — menus non atteints";EmulationHint.Text=message;_menuActive=false;_menuFailed=true;EmulationDetails.IsExpanded=true;RemotePanel.IsEnabled=false;EmulationStartButton.IsEnabled=true;}
            if(kind=="input_ready"&&_menuActive){RemotePanel.IsEnabled=true;EmulationState.Text="Entrée LG disponible — navigation à vérifier";EmulationHint.Text=message;}
            if(kind=="ended"){_menuActive=false;RemotePanel.IsEnabled=false;EmulationStartButton.IsEnabled=true;EmulationState.Text="Programme LG terminé";EmulationHint.Text=message;}
            if(kind=="stopped") {if(!_menuFailed){EmulationState.Text="Moteur arrêté";EmulationHint.Text=message;} _menuActive=false;RemotePanel.IsEnabled=false;EmulationStartButton.IsEnabled=true;EmulationStopButton.IsEnabled=false; }
            if(kind=="key")EmulationLastKey.Text=message;
        }));
        _menuSession.Frame+=(pixels,width,height,sessionId)=>Dispatcher.BeginInvoke(new Action(()=>
        {
            if(sessionId!=_menuSession.SessionId||!_menuActive)return;
            var bitmap=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,pixels,width*4);bitmap.Freeze();
            EmulationScreen.Source=bitmap;EmulationEmpty.Visibility=Visibility.Collapsed;
            EmulationState.Text="Affichage du programme LG";EmulationHint.Text="Image reçue de la mémoire d’affichage virtuelle. La navigation reste à vérifier.";
        }));
        Closed+=(_,_)=>_menuSession.Dispose();
        Loaded+=(_,_)=>
        {
            var args=Environment.GetCommandLineArgs();
            var extractionOption=Array.IndexOf(args,"--extraction");
            if(extractionOption>=0 && extractionOption+1<args.Length)
            {
                LoadExtraction(args[extractionOption+1]);
                if(args.Contains("--graphics"))ShowGraphics();
                return;
            }
            if(args.Contains("--emulation")||args.Contains("--open"))
            {
                var firmware=args.FirstOrDefault(a=>a.EndsWith(".epk",StringComparison.OrdinalIgnoreCase)&&File.Exists(a));
                if(firmware is not null)LoadFirmware(firmware);
                if(args.Contains("--emulation"))ShowEmulation();
            }
        };
    }
    private void ShowEmulation_Click(object sender,RoutedEventArgs e)=>ShowEmulation();
    private void ShowEmulation(){HidePages();EmulationPage.Visibility=Visibility.Visible;RefreshEmulationRoot();}
    private void RefreshEmulationRoot()
    {
        if(_menuRoot is null&&_analysis is not null&&!_menuActive)_menuRoot=_analysis.RootPath;
        EmulationSource.Text=_menuRoot??"Ouvrez un firmware extrait ou choisissez une extraction.";
        EmulationSource.ToolTip=_menuRoot;
    }
    private void ChooseEmulationRoot_Click(object sender,RoutedEventArgs e)
    {
        if(_menuActive){EmulationHint.Text="Arrêtez la session avant de changer d’extraction.";return;}
        var dialog=new OpenFolderDialog{Title="Choisir l’extraction contenant RELEASE et RELEASE.sym"};
        if(dialog.ShowDialog(this)==true){_menuRoot=dialog.FolderName;EmulationSource.Text=_menuRoot;EmulationSource.ToolTip=_menuRoot;}
    }
    private void StartEmulation_Click(object sender,RoutedEventArgs e)
    {
        if(_menuRoot is null){ChooseEmulationRoot_Click(sender,e);if(_menuRoot is null)return;}
        try
        {
            _menuSession.Stop();_menuFailed=false;EmulationDetails.IsExpanded=false;EmulationLog.Clear();EmulationScreen.Source=null;EmulationEmpty.Visibility=Visibility.Visible;
            EmulationState.Text="Chargement…";EmulationHint.Text="Chargement du programme original dans le moteur MIPS.";
            EmulationCounter.Text="Aucun menu validé";EmulationLastKey.Text="Aucune touche envoyée";
            _menuSession.Start(_menuRoot);_menuActive=true;RemotePanel.IsEnabled=false;
            EmulationStartButton.IsEnabled=false;EmulationStopButton.IsEnabled=true;
        }
        catch(Exception ex){EmulationState.Text="Démarrage impossible";EmulationHint.Text=ex.Message;_menuActive=false;RemotePanel.IsEnabled=false;EmulationStartButton.IsEnabled=true;}
    }
    private void StopEmulation_Click(object sender,RoutedEventArgs e)
    {
        _menuActive=false;_menuSession.Stop();RemotePanel.IsEnabled=false;EmulationStartButton.IsEnabled=true;EmulationStopButton.IsEnabled=false;
        EmulationState.Text="Session arrêtée";EmulationHint.Text="Vous pouvez démarrer une nouvelle session.";
    }
    private void RemoteKey_Click(object sender,RoutedEventArgs e)
    {
        if(sender is not Button {Tag:string value} button||!_menuActive||!RemotePanel.IsEnabled)return;
        if(!int.TryParse(value,System.Globalization.NumberStyles.HexNumber,null,out var code))return;
        try{_menuSession.Key(code,button.ToolTip?.ToString()??button.Content?.ToString()??"Touche");EmulationLastKey.Text=$"Touche envoyée au moteur : 0x{code:X2} — réaction LG en attente";}
        catch(Exception ex){EmulationLastKey.Text=ex.Message;}
    }
}
