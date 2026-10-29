using System.IO;
using System.Windows;
using System.Windows.Controls;
using LGFirmwareExplorer.Models;
using LGFirmwareExplorer.Services;
using Microsoft.Win32;

namespace LGFirmwareExplorer;

public partial class MainWindow
{
    private SymbolCatalog? _symbolCatalog;
    private CancellationTokenSource? _symbolCancellation;
    private int _symbolLoadId;
    private string? _compareA,_compareB,_lastBatchDirectory;
    private ExtractionComparison? _comparison;
    private CancellationTokenSource? _comparisonCancellation,_batchCancellation;

    private void ShowSymbols_Click(object sender,RoutedEventArgs e){HidePages();SymbolsPage.Visibility=Visibility.Visible;SymbolsTab.IsChecked=true;}
    private void ShowComparison_Click(object sender,RoutedEventArgs e)
    {
        HidePages();ComparisonPage.Visibility=Visibility.Visible;ComparisonTab.IsChecked=true;
        if(_compareA is null&&_analysis is not null)_compareA=_analysis.RootPath;
        RefreshComparisonPaths();
    }
    private void ClearSymbolsView()
    {
        _symbolCancellation?.Cancel();_symbolLoadId++;_symbolCatalog=null;SymbolsGrid.ItemsSource=null;
        SymbolsSummaryText.Text="Aucune carte de symboles chargée";SymbolSourceText.Text="Ouvrez une extraction ou choisissez un fichier .sym.";
    }
    private async void LoadSymbolsForAnalysis()
    {
        if(_analysis is null)return;
        var paths=_analysis.Items.Where(i=>i.Source is FileInfo&&i.Name.EndsWith(".sym",StringComparison.OrdinalIgnoreCase)).Select(i=>i.Source!.FullName).Take(2).ToList();
        if(paths.Count==1)await LoadSymbolCatalogAsync(paths[0]);
        else SymbolsSummaryText.Text=paths.Count==0?"Aucun fichier .sym détecté":"Plusieurs cartes détectées : choisissez un fichier .sym.";
    }
    private async Task LoadSymbolCatalogAsync(string path)
    {
        _symbolCancellation?.Cancel();var cancellation=new CancellationTokenSource();_symbolCancellation=cancellation;var generation=++_symbolLoadId;
        _symbolCatalog=null;SymbolsGrid.ItemsSource=null;SymbolsSummaryText.Text="Lecture de la carte de symboles…";SymbolSourceText.Text=path;SymbolSourceText.ToolTip=path;
        try
        {
            var result=await Task.Run(()=>SymbolSearchService.Read(path,cancellation.Token));
            if(generation!=_symbolLoadId)return;
            _symbolCatalog=result;ApplySymbolSearch();
        }
        catch(OperationCanceledException){}
        catch(Exception ex){if(generation==_symbolLoadId){SymbolsSummaryText.Text="Lecture impossible : "+ex.Message;AppendLog("[symboles] "+ex.Message);}}
        finally{if(ReferenceEquals(_symbolCancellation,cancellation))_symbolCancellation=null;cancellation.Dispose();}
    }
    private async void OpenSymbols_Click(object sender,RoutedEventArgs e)
    {
        var dialog=new OpenFileDialog{Title="Choisir une carte de symboles LG",Filter="Symboles LG|*.sym|Tous les fichiers|*.*",CheckFileExists=true};
        if(dialog.ShowDialog(this)==true)await LoadSymbolCatalogAsync(dialog.FileName);
    }
    private void SymbolSearch_Changed(object sender,TextChangedEventArgs e){if(SymbolsGrid is not null&&SymbolSearchBox is not null)ApplySymbolSearch();}
    private void ApplySymbolSearch()
    {
        if(_symbolCatalog is null)return;
        var rows=SymbolSearchService.Filter(_symbolCatalog.Symbols,SymbolSearchBox.Text);SymbolsGrid.ItemsSource=rows;
        SymbolsSummaryText.Text=$"{rows.Count:N0} résultat(s) sur {_symbolCatalog.Symbols.Count:N0} symboles"+(_symbolCatalog.SkippedCount>0?$" • {_symbolCatalog.SkippedCount} entrée(s) invalide(s) ignorée(s)":"");
    }
    private void RefreshComparisonPaths()
    {
        ComparisonPathA.Text=_compareA??"Extraction A — référence";ComparisonPathA.ToolTip=_compareA;
        ComparisonPathB.Text=_compareB??"Extraction B — à comparer";ComparisonPathB.ToolTip=_compareB;
        CompareButton.IsEnabled=_comparisonCancellation is null&&_compareA is not null&&_compareB is not null;
    }
    private void ChooseComparisonA_Click(object sender,RoutedEventArgs e)=>ChooseComparisonFolder(true);
    private void ChooseComparisonB_Click(object sender,RoutedEventArgs e)=>ChooseComparisonFolder(false);
    private void ChooseComparisonFolder(bool first)
    {
        if(_comparisonCancellation is not null)return;
        var dialog=new OpenFolderDialog{Title=first?"Choisir l’extraction A (référence)":"Choisir l’extraction B"};
        if(dialog.ShowDialog(this)!=true)return;
        if(first)_compareA=dialog.FolderName;else _compareB=dialog.FolderName;
        _comparison=null;ComparisonGrid.ItemsSource=null;ExportComparisonButton.IsEnabled=false;ComparisonSummary.Text="Dossiers modifiés : relancez la comparaison.";ComparisonEmptyText.Visibility=Visibility.Collapsed;RefreshComparisonPaths();
    }
    private async void CompareExtractions_Click(object sender,RoutedEventArgs e)
    {
        if(_compareA is null||_compareB is null||_comparisonCancellation is not null)return;
        var a=_compareA;var b=_compareB;var cancellation=new CancellationTokenSource();_comparisonCancellation=cancellation;
        ChooseComparisonAButton.IsEnabled=false;ChooseComparisonBButton.IsEnabled=false;CompareButton.IsEnabled=false;CancelComparisonButton.Visibility=Visibility.Visible;ExportComparisonButton.IsEnabled=false;
        _comparison=null;ComparisonGrid.ItemsSource=null;ComparisonEmptyText.Visibility=Visibility.Collapsed;
        try
        {
            var progress=new Progress<string>(message=>ComparisonSummary.Text=message);
            var service=new ExtractionComparisonService();
            var result=await Task.Run(()=>service.CompareAsync(a,b,progress,cancellation.Token));
            _comparison=result;_compareA=result.RootA;_compareB=result.RootB;RefreshComparisonPaths();ApplyComparisonFilter();ExportComparisonButton.IsEnabled=true;
        }
        catch(OperationCanceledException){ComparisonSummary.Text="Comparaison annulée. Aucun fichier n’a été modifié.";}
        catch(Exception ex){ComparisonSummary.Text="Comparaison impossible : "+ex.Message;AppendLog("[comparaison] "+ex.Message);}
        finally{_comparisonCancellation=null;cancellation.Dispose();ChooseComparisonAButton.IsEnabled=true;ChooseComparisonBButton.IsEnabled=true;CancelComparisonButton.Visibility=Visibility.Collapsed;RefreshComparisonPaths();}
    }
    private void CancelComparison_Click(object sender,RoutedEventArgs e)=>_comparisonCancellation?.Cancel();
    private void ComparisonFilter_Changed(object sender,RoutedEventArgs e){if(ComparisonGrid is not null&&ComparisonSearchBox is not null&&HideIdenticalCheck is not null)ApplyComparisonFilter();}
    private void ApplyComparisonFilter()
    {
        if(_comparison is null)return;
        var rows=_comparison.Files.Where(f=>(HideIdenticalCheck.IsChecked!=true||f.Difference!=FileDifference.Identical)&&(f.RelativePath.Contains(ComparisonSearchBox.Text,StringComparison.OrdinalIgnoreCase)||f.State.Contains(ComparisonSearchBox.Text,StringComparison.OrdinalIgnoreCase))).ToList();
        ComparisonGrid.ItemsSource=rows;ComparisonEmptyText.Visibility=rows.Count==0?Visibility.Visible:Visibility.Collapsed;
        ComparisonEmptyText.Text=_comparison.Files.All(f=>f.Difference==FileDifference.Identical)?"Les fichiers comparés sont identiques.":"Aucun fichier ne correspond au filtre.";
        var counts=_comparison.Files.GroupBy(f=>f.Difference).ToDictionary(g=>g.Key,g=>g.Count());
        int Count(FileDifference difference)=>counts.GetValueOrDefault(difference);
        ComparisonSummary.Text=$"{Count(FileDifference.Modified)} modifié(s) • {Count(FileDifference.Added)} ajouté(s) • {Count(FileDifference.Removed)} supprimé(s) • {Count(FileDifference.Identical)} identique(s) • {Count(FileDifference.Error)} erreur(s)"+(_comparison.Warnings.Count>0?$" • {_comparison.Warnings.Count} lien(s) ignoré(s)":"");
        ComparisonSummary.ToolTip=string.Join(Environment.NewLine,_comparison.Warnings);
    }
    private void ExportComparison_Click(object sender,RoutedEventArgs e)
    {
        if(_comparison is null)return;
        var dialog=new SaveFileDialog{Title="Exporter la comparaison complète",Filter="Inventaire CSV|*.csv",FileName="Comparaison_firmwares.csv",AddExtension=true,DefaultExt=".csv"};
        if(dialog.ShowDialog(this)!=true)return;
        try{ExtractionComparisonService.ExportCsv(_comparison,dialog.FileName);StatusText.Text="Comparaison exportée en CSV";}
        catch(Exception ex){MessageBox.Show(this,ex.Message+"\nChoisissez un nouveau fichier en dehors des extractions.","Export impossible",MessageBoxButton.OK,MessageBoxImage.Information);}
    }
    private async void ExportFilteredGraphics_Click(object sender,RoutedEventArgs e)
    {
        if(_batchCancellation is not null){_batchCancellation.Cancel();return;}
        if(_graphicsCatalog is null||_analysis is null)return;
        var images=_filteredGraphics.ToList();
        if(images.Count==0)return;
        var dialog=new OpenFolderDialog{Title=$"Choisir le dossier parent pour exporter {images.Count} image(s)"};
        if(dialog.ShowDialog(this)!=true)return;
        var catalog=_graphicsCatalog;var root=_analysis.RootPath;var cancellation=new CancellationTokenSource();_batchCancellation=cancellation;
        ExportFilteredGraphicsButton.Content="Annuler l’export";ExportFilteredGraphicsButton.IsEnabled=true;
        try
        {
            var progress=new Progress<string>(message=>{if(ReferenceEquals(_graphicsCatalog,catalog))BatchExportStatus.Text=message;});
            var result=await Task.Run(()=>GraphicBatchExportService.Export(catalog,images,dialog.FolderName,root,progress,cancellation.Token));
            _lastBatchDirectory=result.Directory;
            if(ReferenceEquals(_graphicsCatalog,catalog))
            {
                BatchExportStatus.Text=$"{result.Exported:N0} PNG exporté(s), {result.Failed} échec(s)"+(result.Cancelled?" — export annulé":"");
                BatchExportStatus.ToolTip=result.Directory;OpenBatchFolderButton.Visibility=Visibility.Visible;
            }
            AppendLog($"[export en lot] {result.Exported}/{result.Requested} PNG, {result.Failed} erreurs, annulé={result.Cancelled} — {result.Directory}");
        }
        catch(OperationCanceledException){BatchExportStatus.Text="Export annulé avant création du dossier.";}
        catch(Exception ex){BatchExportStatus.Text="Export interrompu : "+ex.Message;BatchExportStatus.ToolTip=ex.Message;}
        finally
        {
            _batchCancellation=null;cancellation.Dispose();ExportFilteredGraphicsButton.Content="Exporter les résultats en PNG…";
            ExportFilteredGraphicsButton.IsEnabled=_graphicsCatalog is not null&&_filteredGraphics.Count>0;
        }
    }
    private void OpenBatchFolder_Click(object sender,RoutedEventArgs e)
    {
        if(_lastBatchDirectory is not null&&Directory.Exists(_lastBatchDirectory))System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe",$"\"{_lastBatchDirectory}\""){UseShellExecute=true});
    }
}
