using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using LGFirmwareExplorer.Models;
using LGFirmwareExplorer.Services;
using Microsoft.Win32;

namespace LGFirmwareExplorer;

public partial class MainWindow
{
    private const int GraphicsPageSize = 36;
    private IReadOnlyList<GraphicResource> _filteredGraphics = [];
    private int _graphicsPage;
    private CancellationTokenSource? _thumbnailCancellation, _reportCancellation;
    private readonly Dictionary<GraphicResource, System.Windows.Media.Imaging.BitmapSource> _thumbnailCache = [];

    private void OpenExtraction_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Ouvrir une extraction existante" };
        if (dialog.ShowDialog(this) == true) LoadExtraction(dialog.FolderName);
    }

    private void LoadExtraction(string path)
    {
        if (_runCancellation is not null) return;
        try
        {
            var directory = new DirectoryInfo(path);
            if (!directory.Exists) throw new DirectoryNotFoundException("Le dossier est introuvable.");
            _firmwarePath = null;
            _outputPath = directory.FullName;
            _analysis = null;
            _graphicsCatalog = null;
            _programArchitecture = null;
            ClearModuleViews();
            FirmwareTitle.Text = directory.Name;
            FirmwareSubtitle.Text = "Extraction existante • aucun firmware source associé";
            FirmwareTypeText.Text = "Dossier";
            AnalyzeToolbarButton.IsEnabled = true;
            ExtractToolbarButton.IsEnabled = false;
            OpenOutputToolbarButton.IsEnabled = true;
            BuildCurrentTree();
            ShowNeutralAnalysis(directory.Name, "Lecture d’une extraction existante.");
            AnalyzeExtraction(isPartial: false);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Ouverture de l’extraction", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void ShowTreeView()
    {
        FirmwareTree.Visibility = Visibility.Visible;
        InventoryGrid.Visibility = Visibility.Collapsed;
    }

    private void InventoryView_Click(object sender, RoutedEventArgs e)
    {
        FirmwareTree.Visibility = Visibility.Collapsed;
        InventoryGrid.Visibility = Visibility.Visible;
        if (InventoryGrid.SelectedItem is AnalysisItem item) ShowAnalysisItem(item);
        else ShowAnalysisSummary();
    }

    private void Inventory_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (InventoryGrid.SelectedItem is AnalysisItem item) ShowAnalysisItem(item);
    }

    private void ClearGraphicPages()
    {
        _thumbnailCancellation?.Cancel();
        _thumbnailCache.Clear();
        _filteredGraphics = [];
        _graphicsPage = 0;
        GraphicsPageText.Text = "0 / 0";
        PreviousGraphicsPageButton.IsEnabled = NextGraphicsPageButton.IsEnabled = false;
        ExportFilteredGraphicsButton.IsEnabled = false;
    }

    private void GraphicsView_Click(object sender, RoutedEventArgs e)
    {
        if (GraphicsList is null) return;
        GraphicsList.ItemTemplate = (DataTemplate)GraphicsPage.FindResource(
            GalleryModeButton.IsChecked == true ? "GraphicGalleryTemplate" : "GraphicListTemplate");
    }

    private void PreviousGraphicsPage_Click(object sender, RoutedEventArgs e)
    {
        if (_graphicsPage <= 0) return;
        _graphicsPage--;
        ShowGraphicPage();
    }

    private void NextGraphicsPage_Click(object sender, RoutedEventArgs e)
    {
        if ((_graphicsPage + 1) * GraphicsPageSize >= _filteredGraphics.Count) return;
        _graphicsPage++;
        ShowGraphicPage();
    }

    private async void ShowGraphicPage(GraphicResource? selected = null)
    {
        _thumbnailCancellation?.Cancel();
        var cancellation = new CancellationTokenSource();
        _thumbnailCancellation = cancellation;
        var token = cancellation.Token;
        var catalog = _graphicsCatalog;
        if (selected is not null)
        {
            var index = _filteredGraphics.ToList().IndexOf(selected);
            if (index >= 0) _graphicsPage = index / GraphicsPageSize;
        }
        var pages = (_filteredGraphics.Count + GraphicsPageSize - 1) / GraphicsPageSize;
        _graphicsPage = Math.Clamp(_graphicsPage, 0, Math.Max(0, pages - 1));
        var tiles = _filteredGraphics.Skip(_graphicsPage * GraphicsPageSize).Take(GraphicsPageSize)
            .Select(resource => new GraphicTile(resource)).ToList();
        GraphicsList.ItemsSource = tiles;
        GraphicsList.SelectedItem = tiles.FirstOrDefault(tile => tile.Resource == selected) ?? tiles.FirstOrDefault();
        if (GraphicsList.SelectedItem is not null) GraphicsList.ScrollIntoView(GraphicsList.SelectedItem);
        GraphicsPageText.Text = pages == 0 ? "0 / 0" : $"{_graphicsPage + 1} / {pages}";
        GraphicsPageText.ToolTip = "36 ressources par page. L’export porte sur tous les résultats des filtres.";
        PreviousGraphicsPageButton.IsEnabled = _graphicsPage > 0;
        NextGraphicsPageButton.IsEnabled = _graphicsPage + 1 < pages;
        try
        {
            if (catalog is null) return;
            foreach (var tile in tiles)
            {
                token.ThrowIfCancellationRequested();
                if (_thumbnailCache.TryGetValue(tile.Resource, out var cached))
                {
                    tile.Complete(cached, "");
                    continue;
                }
                try
                {
                    var bitmap = await Task.Run(() => GraphicThumbnailService.Create(catalog.ImageDatabasePath, tile.Resource, token), token);
                    token.ThrowIfCancellationRequested();
                    if (!ReferenceEquals(_graphicsCatalog, catalog)) return;
                    // Bounded cache: at most three pages of small frozen bitmaps.
                    if (_thumbnailCache.Count >= GraphicsPageSize * 3) _thumbnailCache.Remove(_thumbnailCache.Keys.First());
                    _thumbnailCache[tile.Resource] = bitmap;
                    tile.Complete(bitmap, "");
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or OverflowException)
                {
                    tile.Complete(null, "Aperçu indisponible");
                }
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (ReferenceEquals(_thumbnailCancellation, cancellation)) _thumbnailCancellation = null;
            cancellation.Dispose();
        }
    }

    private void UpdateReportAvailability()
    {
        ExportReportButton.IsEnabled = ExportReportMenuItem.IsEnabled = _analysis is not null && _reportCancellation is null && _runCancellation is null;
    }

    private async void ExportReport_Click(object sender, RoutedEventArgs e)
    {
        if (_analysis is null || _reportCancellation is not null) return;
        var analysis = _analysis;
        var graphics = _graphicsCatalog;
        var architecture = _programArchitecture;
        var source = _firmwarePath;
        var dialog = new SaveFileDialog
        {
            Title = "Exporter le rapport d’analyse", Filter = "Rapport HTML|*.html",
            DefaultExt = ".html", AddExtension = true,
            InitialDirectory = source is null ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : Path.GetDirectoryName(source),
            FileName = $"Rapport_LG_{analysis.Version}_{DateTime.Now:yyyyMMdd_HHmmss}.html"
        };
        if (dialog.ShowDialog(this) != true) return;
        var cancellation = new CancellationTokenSource();
        _reportCancellation = cancellation;
        UpdateReportAvailability();
        StatusText.Text = "Préparation du rapport et calcul des empreintes…";
        try
        {
            await Task.Run(() => AnalysisReportService.ExportAsync(dialog.FileName, analysis, source, graphics, architecture, cancellation.Token));
            if (!ReferenceEquals(_analysis, analysis)) return;
            StatusText.Text = $"Rapport exporté : {Path.GetFileName(dialog.FileName)}";
            AppendLog($"[rapport] {dialog.FileName} — inventaire, indices et empreintes au moment de l’export.");
            try { Process.Start(new ProcessStartInfo(dialog.FileName) { UseShellExecute = true }); }
            catch (Exception ex) { AppendLog("[rapport] Fichier exporté ; ouverture automatique indisponible : " + ex.Message); }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (ReferenceEquals(_analysis, analysis))
            {
                StatusText.Text = "Rapport : " + ex.Message;
                MessageBox.Show(this, ex.Message + "\nChoisissez un nouveau fichier en dehors de l’extraction.", "Rapport", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        finally
        {
            if (ReferenceEquals(_reportCancellation, cancellation)) _reportCancellation = null;
            cancellation.Dispose();
            UpdateReportAvailability();
        }
    }
}
