using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using LGFirmwareExplorer.Models;
using LGFirmwareExplorer.Services;
using Microsoft.Win32;

namespace LGFirmwareExplorer;

public partial class MainWindow : Window
{
    private readonly EngineService _engine = new();
    private readonly HistoryService _historyService = new();
    private readonly FirmwareAnalysisService _analysisService = new();
    private readonly GraphicsCatalogService _graphicsService = new();
    private readonly ProgramArchitectureService _architectureService = new();
    private readonly ObservableCollection<PropertyEntry> _properties = [];
    private CancellationTokenSource? _runCancellation;
    private string? _firmwarePath;
    private string? _outputPath;
    private FirmwareAnalysis? _analysis;
    private GraphicsCatalog? _graphicsCatalog;
    private ProgramArchitecture? _programArchitecture;
    private bool _logicalTreeView = true;

    public MainWindow()
    {
        InitializeComponent();
        InitializeEmulation();
        Closed+=(_,_)=>{_symbolCancellation?.Cancel();_comparisonCancellation?.Cancel();_batchCancellation?.Cancel();_thumbnailCancellation?.Cancel();_reportCancellation?.Cancel();};
        PropertiesGrid.ItemsSource = _properties;
        SetEngineState();
        ShowNeutralAnalysis("Aucun firmware ouvert", "Ouvrez un fichier EPK pour commencer l’analyse.");
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.O && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SelectFirmware_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
    }

    private void SetEngineState()
    {
        var missing = _engine.MissingComponents;
        if (missing.Count == 0)
        {
            StatusText.Text = "Prêt";
            return;
        }

        StatusText.Text = $"Moteur incomplet : {missing.Count} composant{(missing.Count > 1 ? "s" : string.Empty)} manquant{(missing.Count > 1 ? "s" : string.Empty)}";
        StatusText.ToolTip = "Éléments manquants : " + string.Join(", ", missing);
        ExtractToolbarButton.IsEnabled = false;
    }

    private void SelectFirmware_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Ouvrir un firmware LG",
            Filter = "Firmware LG EPK|*.epk|Firmwares et images|*.bin;*.pak;*.img;*.upg;*.pkg;*.fw|Tous les fichiers|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) == true)
            LoadFirmware(dialog.FileName);
    }

    private async void LoadFirmware(string path)
    {
        try
        {
            var file = new FileInfo(path);
            if (file.Extension.Equals(".zip", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this,
                    "Ce fichier est une archive ZIP. Décompressez-la puis ouvrez le fichier .epk qu’elle contient.",
                    "Archive à décompresser", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (file.Length < 128)
                throw new InvalidDataException("Le fichier est trop petit pour contenir un firmware exploitable.");

            _firmwarePath = file.FullName;
            _outputPath = System.IO.Path.Combine(file.DirectoryName!, $"Extraction_{System.IO.Path.GetFileNameWithoutExtension(file.Name)}");
            _analysis = null;
            _graphicsCatalog = null;
            _programArchitecture = null;
            ClearModuleViews();

            FirmwareTitle.Text = file.Name;
            FirmwareSubtitle.Text = $"{FormatSize(file.Length)}  •  Modifié le {file.LastWriteTime:dd/MM/yyyy à HH:mm}";
            FirmwareTypeText.Text = string.IsNullOrWhiteSpace(file.Extension) ? "Fichier" : file.Extension.Trim('.').ToUpperInvariant();
            AnalyzeToolbarButton.IsEnabled = true;
            ExtractToolbarButton.IsEnabled = _engine.IsAvailable;
            OpenOutputToolbarButton.IsEnabled = Directory.Exists(_outputPath);
            FileCountText.Text = "1 fichier source";
            StatusText.Text = "Vérification du fichier…";
            ShowFirmware();
            BuildCurrentTree(file);
            SetFileProperties(file, "Calcul en cours…");

            await using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, true);
            var hash = await SHA256.HashDataAsync(stream);
            SetFileProperties(file, Convert.ToHexString(hash).ToLowerInvariant());

            if (_outputPath is not null && DirectoryHasContent(_outputPath))
                AnalyzeExtraction(isPartial: false, quiet: true);
            else
                StatusText.Text = "Firmware prêt à être extrait";
            if(Environment.GetCommandLineArgs().Contains("--emulation"))ShowEmulation();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Impossible d’ouvrir ce fichier", MessageBoxButton.OK, MessageBoxImage.Warning);
            StatusText.Text = "Erreur lors de l’ouverture";
        }
    }

    private void SetFileProperties(FileInfo file, string hash)
    {
        _properties.Clear();
        _properties.Add(new PropertyEntry("Nom", file.Name));
        _properties.Add(new PropertyEntry("Type", string.IsNullOrWhiteSpace(file.Extension) ? "Non déterminé" : file.Extension.Trim('.').ToUpperInvariant()));
        _properties.Add(new PropertyEntry("Taille", $"{FormatSize(file.Length)} ({file.Length:N0} octets)"));
        _properties.Add(new PropertyEntry("Modifié le", file.LastWriteTime.ToString("dd/MM/yyyy HH:mm:ss")));
        _properties.Add(new PropertyEntry("Emplacement", file.DirectoryName ?? "—"));
        _properties.Add(new PropertyEntry("SHA-256", hash));
        ShowNeutralAnalysis(file.Name, "Fichier source du firmware. Il est lu sans être modifié.");
    }

    private void BuildCurrentTree(FileInfo? source = null)
    {
        FirmwareTree.Items.Clear();
        source ??= _firmwarePath is not null && File.Exists(_firmwarePath) ? new FileInfo(_firmwarePath) : null;

        if (_logicalTreeView && _analysis is not null)
        {
            BuildLogicalTree();
            return;
        }

        if (source is not null)
        {
            var sourceNode = new TreeViewItem { Header = "Fichier source", Tag = source, IsExpanded = true };
            sourceNode.Items.Add(new TreeViewItem { Header = source.Name, Tag = source });
            FirmwareTree.Items.Add(sourceNode);
        }

        if (_outputPath is not null && Directory.Exists(_outputPath))
        {
            var extractionNode = CreateDirectoryNode(new DirectoryInfo(_outputPath), "Contenu extrait");
            extractionNode.IsExpanded = true;
            FirmwareTree.Items.Add(extractionNode);
        }
    }

    private void BuildLogicalTree()
    {
        if (_analysis is null) return;
        var root = new TreeViewItem { Header = $"Firmware {_analysis.Version}", Tag = _analysis, IsExpanded = true };
        var categoryOrder = new[] { "Démarrage et noyau", "Application LG", "Ressources graphiques", "Polices et affichage", "Autres éléments" };
        foreach (var category in categoryOrder)
        {
            var items = _analysis.Items.Where(item => item.Category == category).ToList();
            if (items.Count == 0) continue;
            var categoryNode = new TreeViewItem { Header = $"{category} ({items.Count})", IsExpanded = true };
            foreach (var item in items) categoryNode.Items.Add(CreateAnalysisNode(item));
            root.Items.Add(categoryNode);
        }
        FirmwareTree.Items.Add(root);
    }

    private TreeViewItem CreateAnalysisNode(AnalysisItem item)
    {
        var node = new TreeViewItem
        {
            Header = CreateAnalysisHeader(item),
            Tag = item,
            ToolTip = $"{item.Kind}\n{item.LevelLabel} — {item.Confidence}"
        };
        AutomationProperties.SetName(node, item.Name);
        AutomationProperties.SetHelpText(node, $"{item.Kind}. {item.LevelLabel}. Confiance : {item.Confidence}.");
        return node;
    }

    private StackPanel CreateAnalysisHeader(AnalysisItem item)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(new Ellipse { Width = 8, Height = 8, Margin = new Thickness(2, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, Fill = GetLevelBrush(item.Level) });
        panel.Children.Add(new TextBlock { Text = item.Name, VerticalAlignment = VerticalAlignment.Center });
        return panel;
    }

    private TreeViewItem CreateDirectoryNode(DirectoryInfo directory, string? label = null)
    {
        var node = new TreeViewItem { Header = label ?? directory.Name, Tag = directory };
        node.Items.Add("Chargement…");
        node.Expanded += DirectoryNode_Expanded;
        return node;
    }

    private void DirectoryNode_Expanded(object sender, RoutedEventArgs e)
    {
        if (sender is not TreeViewItem node || node.Tag is not DirectoryInfo directory) return;
        if (node.Items.Count != 1 || node.Items[0] is not string) return;
        node.Items.Clear();
        try
        {
            foreach (var subdirectory in directory.EnumerateDirectories().OrderBy(item => item.Name)) node.Items.Add(CreateDirectoryNode(subdirectory));
            foreach (var file in directory.EnumerateFiles().OrderBy(item => item.Name))
            {
                var item = FindAnalysisItem(file.FullName);
                node.Items.Add(item is null ? new TreeViewItem { Header = file.Name, Tag = file } : CreateAnalysisNode(item));
            }
        }
        catch (UnauthorizedAccessException) { node.Items.Add(new TreeViewItem { Header = "Accès refusé", IsEnabled = false }); }
        catch (IOException ex) { node.Items.Add(new TreeViewItem { Header = ex.Message, IsEnabled = false }); }
    }

    private AnalysisItem? FindAnalysisItem(string path) => _analysis?.Items.FirstOrDefault(item =>
        item.Source is FileInfo file && string.Equals(file.FullName, path, StringComparison.OrdinalIgnoreCase));

    private void FirmwareTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is not TreeViewItem node) return;
        switch (node.Tag)
        {
            case AnalysisItem item: ShowAnalysisItem(item); break;
            case FirmwareAnalysis: ShowAnalysisSummary(); break;
            case FileInfo file:
                var analyzed = FindAnalysisItem(file.FullName);
                if (analyzed is not null) ShowAnalysisItem(analyzed); else ShowBasicFile(file);
                break;
            case DirectoryInfo directory: ShowDirectory(directory); break;
        }
    }

    private void ShowAnalysisItem(AnalysisItem item)
    {
        _properties.Clear();
        _properties.Add(new PropertyEntry("Nom", item.Name));
        _properties.Add(new PropertyEntry("Groupe logique", item.Category));
        _properties.Add(new PropertyEntry("Type détecté", item.Kind));
        _properties.Add(new PropertyEntry("Rôle", item.Role));
        _properties.Add(new PropertyEntry("Confiance", item.Confidence));
        _properties.Add(new PropertyEntry("Identification", AnalysisEvidenceService.Describe(item)));
        _properties.Add(new PropertyEntry("Explication complète", item.Explanation));
        _properties.Add(new PropertyEntry("Niveau", item.LevelLabel));
        _properties.Add(new PropertyEntry("Précaution", item.SafetyExplanation));
        if (item.Source is FileInfo file)
        {
            _properties.Add(new PropertyEntry("Taille", $"{FormatSize(file.Length)} ({file.Length:N0} octets)"));
            _properties.Add(new PropertyEntry("Emplacement", file.DirectoryName ?? "—"));
        }
        if (item.Details is not null) foreach (var detail in item.Details) _properties.Add(detail);
        SetAnalysisPanel(item.Name, item.LevelLabel, item.Role, item.Explanation, GetLevelBrush(item.Level));
    }

    private void ShowAnalysisSummary()
    {
        if (_analysis is null) return;
        _properties.Clear();
        _properties.Add(new PropertyEntry("Version", _analysis.Version));
        _properties.Add(new PropertyEntry("Identifiant OTA", _analysis.OtaId));
        _properties.Add(new PropertyEntry("Fichiers analysés", _analysis.Items.Count.ToString()));
        _properties.Add(new PropertyEntry("Verts", _analysis.GreenCount.ToString()));
        _properties.Add(new PropertyEntry("Jaunes", _analysis.YellowCount.ToString()));
        _properties.Add(new PropertyEntry("Rouges", _analysis.RedCount.ToString()));
        _properties.Add(new PropertyEntry("Dossier", _analysis.RootPath));
        SetAnalysisPanel($"Firmware {_analysis.Version}", _analysis.IsPartial ? "Analyse partielle" : "Analyse terminée",
            "Vue d’ensemble de l’extraction", $"{_analysis.Items.Count} fichiers classés selon leur rôle et leur niveau de modification.",
            (Brush)FindResource("AccentBrush"));
    }

    private void ShowBasicFile(FileInfo file)
    {
        _properties.Clear();
        _properties.Add(new PropertyEntry("Nom", file.Name));
        _properties.Add(new PropertyEntry("Type", string.IsNullOrWhiteSpace(file.Extension) ? "Fichier" : file.Extension.Trim('.').ToUpperInvariant()));
        _properties.Add(new PropertyEntry("Taille", $"{FormatSize(file.Length)} ({file.Length:N0} octets)"));
        _properties.Add(new PropertyEntry("Emplacement", file.DirectoryName ?? "—"));
        ShowNeutralAnalysis(file.Name, "Ce fichier n’a pas encore reçu de classification spécifique.");
    }

    private void ShowDirectory(DirectoryInfo directory)
    {
        _properties.Clear();
        _properties.Add(new PropertyEntry("Dossier", directory.Name));
        _properties.Add(new PropertyEntry("Emplacement", directory.Parent?.FullName ?? directory.FullName));
        ShowNeutralAnalysis(directory.Name, "Dossier de l’arborescence réellement extraite.");
    }

    private void ShowNeutralAnalysis(string title, string explanation) => SetAnalysisPanel(
        title, "Information", "Lecture seule", explanation, (Brush)FindResource("AccentBrush"));

    private void SetAnalysisPanel(string title, string level, string role, string explanation, Brush levelBrush)
    {
        AnalysisTitleText.Text = title;
        AnalysisLevelText.Text = level;
        AnalysisRoleText.Text = role;
        AnalysisExplanationText.Text = explanation;
        AnalysisLevelText.Foreground = levelBrush;
    }

    private Brush GetLevelBrush(ModificationLevel level) => (Brush)FindResource(level switch
    {
        ModificationLevel.Green => "SuccessBrush",
        ModificationLevel.Yellow => "WarningBrush",
        _ => "DangerBrush"
    });

    private void AnalyzeExtraction(bool isPartial, bool quiet = false)
    {
        if (_outputPath is null || !DirectoryHasContent(_outputPath))
        {
            if (!quiet) MessageBox.Show(this, "Aucun contenu extrait n’est disponible pour l’analyse.", "Analyse impossible", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            StatusText.Text = "Analyse automatique en cours…";
            _analysis = _analysisService.Analyze(_outputPath, isPartial);
            RefreshModules();
            LogicalViewButton.IsChecked = true;
            ShowTreeView();
            _logicalTreeView = true;
            BuildCurrentTree();
            ShowAnalysisSummary();
            OpenOutputToolbarButton.IsEnabled = true;
            FileCountText.Text = $"{_analysis.Items.Count} fichiers analysés";
            StatusText.Text = isPartial ? "Analyse partielle disponible" : "Analyse terminée";
            ShowFirmware();
        }
        catch (Exception ex)
        {
            StatusText.Text = "Analyse incomplète";
            AppendLog("[analyse] " + ex.Message);
            if (!quiet) MessageBox.Show(this, ex.Message, "Analyse incomplète", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Analyze_Click(object sender, RoutedEventArgs e)
    {
        if (_outputPath is not null && DirectoryHasContent(_outputPath)) AnalyzeExtraction(isPartial: false);
        else if (_firmwarePath is not null) LoadFirmware(_firmwarePath);
    }

    private void SelectOutput_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Choisir le dossier de sortie", InitialDirectory = _outputPath ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Multiselect = false };
        if (dialog.ShowDialog(this) == true)
        {
            _outputPath = dialog.FolderName;
            OpenOutputToolbarButton.IsEnabled = Directory.Exists(_outputPath);
            StatusText.Text = "Dossier de sortie modifié";
            if (DirectoryHasContent(_outputPath)) AnalyzeExtraction(isPartial: false, quiet: true);
        }
    }

    private async void Run_Click(object sender, RoutedEventArgs e)
    {
        if (_firmwarePath is null || _outputPath is null || !File.Exists(_firmwarePath)) return;
        if (DirectoryHasContent(_outputPath))
        {
            var choice = MessageBox.Show(this,
                "Une extraction existe déjà dans ce dossier.\n\nOui : réutiliser et analyser l’extraction existante\nNon : créer une nouvelle extraction\nAnnuler : ne rien faire",
                "Extraction existante", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (choice == MessageBoxResult.Cancel) return;
            if (choice == MessageBoxResult.Yes) { AnalyzeExtraction(isPartial: false); return; }
            _outputPath = GetAvailableOutputPath(_outputPath);
        }
        var sourceFile = new FileInfo(_firmwarePath);
        if (!HasRecommendedFreeSpace(_outputPath, sourceFile.Length))
        {
            var continueAnyway = MessageBox.Show(this, "L’espace disque disponible semble faible pour l’extraction. Continuer malgré tout ?",
                "Espace disque limité", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (continueAnyway != MessageBoxResult.Yes) return;
        }

        Directory.CreateDirectory(_outputPath);
        _runCancellation = new CancellationTokenSource();
        SetRunningState(true);
        AppendLog($"=== Extraction du {DateTime.Now:dd/MM/yyyy HH:mm:ss} ===");
        AppendLog($"Source : {_firmwarePath}");
        AppendLog($"Sortie : {_outputPath}");
        AppendLog(string.Empty);
        var entry = new HistoryEntry { StartedAt = DateTime.Now, FileName = System.IO.Path.GetFileName(_firmwarePath), FilePath = _firmwarePath, OutputPath = _outputPath, Status = "En cours" };

        try
        {
            var options = new EngineRunOptions(_firmwarePath, _outputPath, VerifySignatureMenuItem.IsChecked, SignatureOnlyMenuItem.IsChecked, DisableUnsquashMenuItem.IsChecked);
            var exitCode = await _engine.RunAsync(options, line => Dispatcher.Invoke(() => AppendLog(line)), _runCancellation.Token);
            entry.ExitCode = exitCode;
            entry.Status = exitCode == 0 ? "Réussie" : "Échec";
            if (exitCode == 0)
            {
                StatusText.Text = "Extraction terminée — analyse automatique";
                AnalyzeExtraction(isPartial: false);
            }
            else if (DirectoryHasContent(_outputPath))
            {
                AppendLog($"[avertissement] Extraction partielle (code {exitCode}). Les éléments disponibles vont être analysés.");
                AnalyzeExtraction(isPartial: true);
            }
            else
            {
                StatusText.Text = $"Échec de l’extraction (code {exitCode})";
                ShowJournal();
            }
        }
        catch (OperationCanceledException)
        {
            entry.Status = "Annulée";
            entry.ExitCode = -1;
            StatusText.Text = "Extraction annulée";
            AppendLog("[annulé] Extraction interrompue par l’utilisateur.");
            if (DirectoryHasContent(_outputPath)) AnalyzeExtraction(isPartial: true, quiet: true);
        }
        catch (Exception ex)
        {
            entry.Status = "Erreur";
            entry.ExitCode = -2;
            StatusText.Text = "Impossible de lancer l’extraction";
            AppendLog("[erreur interface] " + ex);
            ShowJournal();
        }
        finally
        {
            var history = await _historyService.LoadAsync();
            history.Insert(0, entry);
            await _historyService.SaveAsync(history);
            _runCancellation?.Dispose();
            _runCancellation = null;
            SetRunningState(false);
        }
    }

    private void SetRunningState(bool running)
    {
        OpenExtractionToolbarButton.IsEnabled = OpenExtractionMenuItem.IsEnabled = !running;
        AnalyzeToolbarButton.IsEnabled = !running && (_firmwarePath is not null || _analysis is not null);
        ExtractToolbarButton.IsEnabled = !running && _firmwarePath is not null && _engine.IsAvailable;
        ProgressStatusItem.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        CancelStatusItem.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        StatusText.Text = running ? "Extraction en cours…" : StatusText.Text;
        UpdateReportAvailability();
    }

    private void LogicalView_Click(object sender, RoutedEventArgs e) { _logicalTreeView = true; ShowTreeView(); BuildCurrentTree(); }
    private void FilesView_Click(object sender, RoutedEventArgs e) { _logicalTreeView = false; ShowTreeView(); BuildCurrentTree(); }

    private void SignatureOnlyMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (SignatureOnlyMenuItem.IsChecked) { VerifySignatureMenuItem.IsChecked = true; VerifySignatureMenuItem.IsEnabled = false; }
        else VerifySignatureMenuItem.IsEnabled = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => _runCancellation?.Cancel();
    private void ShowFirmware_Click(object sender, RoutedEventArgs e) => ShowFirmware();
    private void ShowGraphics_Click(object sender, RoutedEventArgs e) => ShowGraphics();
    private void ShowArchitecture_Click(object sender, RoutedEventArgs e) => ShowArchitecture();
    private void ShowJournal_Click(object sender, RoutedEventArgs e) => ShowJournal();

    private void HidePages()
    {
        FirmwareTab.IsChecked=false;GraphicsTab.IsChecked=false;ArchitectureTab.IsChecked=false;SymbolsTab.IsChecked=false;ComparisonTab.IsChecked=false;
        SymbolsPage.Visibility=Visibility.Collapsed;
        ComparisonPage.Visibility=Visibility.Collapsed;
        EmulationPage.Visibility = Visibility.Collapsed;
        FirmwarePage.Visibility = Visibility.Collapsed;
        GraphicsPage.Visibility = Visibility.Collapsed;
        ArchitecturePage.Visibility = Visibility.Collapsed;
        JournalPage.Visibility = Visibility.Collapsed;
    }

    private void ShowFirmware() { HidePages(); FirmwarePage.Visibility = Visibility.Visible; FirmwareTab.IsChecked = true; }
    private void ShowGraphics() { HidePages(); GraphicsPage.Visibility = Visibility.Visible; GraphicsTab.IsChecked = true; }
    private void ShowArchitecture() { HidePages(); ArchitecturePage.Visibility = Visibility.Visible; ArchitectureTab.IsChecked = true; }
    private void ShowJournal() { HidePages(); JournalPage.Visibility = Visibility.Visible; }

    private void RefreshModules()
    {
        if (_analysis is null) return;

        _graphicsCatalog = _graphicsService.Analyze(_analysis.RootPath);
        PopulateGraphicsModule();

        _programArchitecture = _architectureService.Analyze(_analysis.RootPath);
        PopulateArchitectureModule();
        LoadSymbolsForAnalysis();

        InventoryGrid.ItemsSource = _analysis.Items;
        UpdateReportAvailability();
    }

    private void ClearModuleViews()
    {
        ClearSymbolsView();
        _batchCancellation?.Cancel();
        BatchExportStatus.Text="";OpenBatchFolderButton.Visibility=Visibility.Collapsed;
        if(_menuActive)StopEmulation_Click(this,new RoutedEventArgs());
        _menuRoot=null;
        GraphicsList.ItemsSource = null;
        ResetGraphicPreview();
        GraphicsResultsText.Text = "0 résultat";
        GraphicsSummaryText.Text = "Aucune ressource analysée";
        GraphicsFormatText.Text = "Extrayez le firmware pour construire le catalogue.";
        GraphicsTitleText.Text = "Aperçu";
        GraphicPreviewMessage.Text = "Sélectionnez une image";
        GraphicPreviewMessage.Visibility = Visibility.Visible;
        GraphicPreviewShape.Visibility = Visibility.Visible;
        GraphicPreviewImage.Source = null;
        GraphicPreviewImage.Visibility = Visibility.Collapsed;
        PalettePanel.Children.Clear();
        FontResourceText.Text = "Aucune ressource UTF détectée";
        ArchitectureTree.Items.Clear();
        ArchitectureFilesGrid.ItemsSource = null;
        ArchitectureSummaryText.Text = "Aucune architecture analysée";
        InventoryGrid.ItemsSource = null;
        _reportCancellation?.Cancel();
        ClearGraphicPages();
        UpdateReportAvailability();
    }

    private void PopulateGraphicsModule()
    {
        _thumbnailCancellation?.Cancel();
        _thumbnailCache.Clear();
        ResetGraphicPreview();
        GraphicsList.ItemsSource = null;
        GraphicsResultsText.Text = "0 résultat";
        if (_graphicsCatalog is null)
        {
            FontResourceText.Text = "Aucune ressource UTF détectée";
            GraphicsSummaryText.Text = "Aucune base d’images détectée";
            GraphicsFormatText.Text = "Le dossier extrait ne contient pas de fichier .lr reconnu.";
            return;
        }

        GraphicsSummaryText.Text = $"{_graphicsCatalog.Images.Count:N0} ressources indexées";
        GraphicsFormatText.Text = $"IDB {_graphicsCatalog.Version}  •  {_graphicsCatalog.DeclaredCount:N0} images annoncées";
        if (_graphicsCatalog.Images.Count != _graphicsCatalog.DeclaredCount)
            GraphicsFormatText.Text += "\nLe nombre indexé diffère de l’en-tête : exhaustivité non confirmée.";
        if (_graphicsCatalog.InvalidEntryCount > 0)
            GraphicsFormatText.Text += $"\n{_graphicsCatalog.InvalidEntryCount} entrée(s) hors limites ignorée(s).";
        ApplyGraphicsFilters();
        FontResourceText.Text = _graphicsCatalog.FontPath is null
            ? "Aucune ressource UTF détectée"
            : $"{System.IO.Path.GetFileName(_graphicsCatalog.FontPath)}  •  {_graphicsCatalog.FontSignature}";
        FontResourceText.ToolTip = _graphicsCatalog.FontPath;
        
    }

    private void GraphicsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ResetGraphicPreview();
        if (GraphicsList.SelectedItem is not GraphicTile { Resource: var resource }) return;

        GraphicsTitleText.Text = resource.Name;
        GraphicDimensionsText.Text = $"Dimensions : {resource.Dimensions}";
        GraphicPackedSizeText.Text = $"Taille compressée : {resource.PackedSize:N0} octets";
        GraphicOffsetText.Text = $"Position dans l’IDB : 0x{resource.Offset:X}";
        GraphicFormatText.Text = $"Format : {resource.Format}\nRGB555 opaque ; bit 15 et transparence non interprétés. Validation sur TV non effectuée.";
        GraphicPaletteText.Text = $"Palette : {resource.PaletteSize:N0} couleurs";
        try
        {
            if (_graphicsCatalog is null) throw new InvalidOperationException("Catalogue indisponible.");
            var decoded = _graphicsService.Decode(_graphicsCatalog.ImageDatabasePath, resource);
            var bitmap = GraphicExportService.CreateBitmap(decoded);
            ExportGraphicButton.IsEnabled = true;
            GraphicPreviewImage.Source = bitmap;
            GraphicPreviewImage.Visibility = Visibility.Visible;
            GraphicPreviewShape.Visibility = Visibility.Collapsed;
            GraphicPreviewMessage.Visibility = Visibility.Collapsed;
            GraphicsStateText.Text = "Ressource décodée";
        }
        catch (Exception exception)
        {
            GraphicPreviewImage.Source = null;
            GraphicPreviewImage.Visibility = Visibility.Collapsed;
            GraphicPreviewShape.Visibility = Visibility.Visible;
            GraphicPreviewMessage.Visibility = Visibility.Visible;
            GraphicPreviewMessage.Text = $"Aperçu indisponible\n\n{exception.Message}";
            GraphicsStateText.Text = "Métadonnées disponibles";
        }

        var ratio = resource.Height > 0 ? (double)resource.Width / resource.Height : 1.0;
        const double maxWidth = 300;
        const double maxHeight = 220;
        if (ratio >= 1)
        {
            GraphicPreviewShape.Width = maxWidth;
            GraphicPreviewShape.Height = Math.Max(24, maxWidth / ratio);
        }
        else
        {
            GraphicPreviewShape.Height = maxHeight;
            GraphicPreviewShape.Width = Math.Max(24, maxHeight * ratio);
        }

        PalettePanel.Children.Clear();
        foreach (var color in resource.Colors)
        {
            var swatch = new Border
            {
                Width = 22,
                Height = 22,
                Margin = new Thickness(0, 0, 5, 5),
                Background = (Brush)new BrushConverter().ConvertFromString(color)!,
                BorderBrush = (Brush)FindResource("BorderBrush"),
                BorderThickness = new Thickness(1),
                ToolTip = color
            };
            PalettePanel.Children.Add(swatch);
        }
        if (resource.Colors.Count == 0)
            PalettePanel.Children.Add(new TextBlock { Text = "Non déterminée", Foreground = (Brush)FindResource("SecondaryTextBrush") });
    }

    private void ResetGraphicPreview()
    {
        ExportGraphicButton.IsEnabled = false;
        GraphicPreviewImage.Source = null;
        GraphicPreviewImage.Visibility = Visibility.Collapsed;
        GraphicPreviewShape.Visibility = Visibility.Collapsed;
        GraphicPreviewMessage.Visibility = Visibility.Visible;
        GraphicPreviewMessage.Text = "Sélectionnez une image";
        GraphicsTitleText.Text = "Aperçu";
        GraphicsStateText.Text = "Lecture seule";
        GraphicDimensionsText.Text = "Dimensions : —";
        GraphicPackedSizeText.Text = "Taille : —";
        GraphicOffsetText.Text = "Position : —";
        GraphicFormatText.Text = "Format : —";
        GraphicPaletteText.Text = "Palette détectée";
        PalettePanel.Children.Clear();
    }

    private void GraphicsFilter_Changed(object sender, RoutedEventArgs e)
    {
        // SelectionChanged can fire while InitializeComponent is still creating the controls.
        if (GraphicsList is null || GraphicsSortBox is null || GraphicsResultsText is null) return;
        ApplyGraphicsFilters();
    }

    private void ResetGraphicsFilters_Click(object sender, RoutedEventArgs e)
    {
        GraphicsSearchBox.Text = "";
        GraphicsSizeFilter.SelectedIndex = 0;
        GraphicsFormatFilter.SelectedIndex = 0;
        GraphicsSortBox.SelectedIndex = 0;
        ApplyGraphicsFilters();
    }

    private void ApplyGraphicsFilters()
    {
        var selected = (GraphicsList.SelectedItem as GraphicTile)?.Resource;
        var images = GraphicsQueryService.Filter(_graphicsCatalog?.Images ?? [], GraphicsSearchBox.Text,
            GraphicsSizeFilter.SelectedIndex, GraphicsFormatFilter.SelectedIndex, GraphicsSortBox.SelectedIndex);
        _filteredGraphics = images;
        _graphicsPage = 0;
        ShowGraphicPage(selected);
        ExportFilteredGraphicsButton.IsEnabled=_batchCancellation is not null||(_graphicsCatalog is not null&&images.Count>0);
        GraphicsResultsText.Text = $"{images.Count:N0} résultat(s) sur {_graphicsCatalog?.Images.Count ?? 0:N0}";
        if (images.Count == 0)
        {
            ResetGraphicPreview();
            GraphicPreviewMessage.Text = _graphicsCatalog is null ? "Aucun catalogue disponible" : "Aucune ressource ne correspond aux filtres";
        }
    }

    private void ExportGraphic_Click(object sender, RoutedEventArgs e)
    {
        if (GraphicPreviewImage.Source is not System.Windows.Media.Imaging.BitmapSource bitmap ||
            GraphicsList.SelectedItem is not GraphicTile { Resource: var resource } || _analysis is null) return;
        var dialog = new SaveFileDialog
        {
            Title = "Exporter la ressource décodée en PNG",
            Filter = "Image PNG|*.png", DefaultExt = ".png", AddExtension = true,
            FileName = $"Image_{resource.Index:D4}_{resource.Width}x{resource.Height}_0x{resource.Offset:X}.png",
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            GraphicExportService.ExportPng(dialog.FileName, bitmap, _analysis.RootPath);
            StatusText.Text = $"PNG exporté : {System.IO.Path.GetFileName(dialog.FileName)}";
            AppendLog($"[export PNG] {dialog.FileName} — IDB {_graphicsCatalog?.ImageDatabasePath}, position 0x{resource.Offset:X}, {resource.Width} × {resource.Height}, RGB555 opaque.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message + "\n\nChoisissez un nouveau nom hors de l’extraction.", "Export PNG impossible", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void PopulateArchitectureModule()
    {
        ArchitectureTree.Items.Clear();
        if (_programArchitecture is null)
        {
            ArchitectureSummaryText.Text = "Aucune carte de symboles RELEASE.sym détectée";
            return;
        }

        ArchitectureSummaryText.Text = $"{_programArchitecture.Modules.Count} groupes  •  {_programArchitecture.SourceFileCount:N0} fichiers source référencés";
        foreach (var module in _programArchitecture.Modules)
        {
            var node = new TreeViewItem
            {
                Header = $"{module.Name} ({module.SourceFiles.Count})",
                Tag = module,
                IsExpanded = false
            };
            foreach (var sourceFile in module.SourceFiles.Take(40))
                node.Items.Add(new TreeViewItem { Header = System.IO.Path.GetFileName(sourceFile), Tag = module, ToolTip = sourceFile });
            if (module.SourceFiles.Count > 40)
                node.Items.Add(new TreeViewItem { Header = $"… {module.SourceFiles.Count - 40} autres fichiers", Tag = module, IsEnabled = false });
            ArchitectureTree.Items.Add(node);
        }

        if (ArchitectureTree.Items.Count > 0 && ArchitectureTree.Items[0] is TreeViewItem first)
            first.IsSelected = true;
    }

    private void ArchitectureTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is not TreeViewItem { Tag: ArchitectureModule module }) return;
        ArchitectureTitleText.Text = module.Name;
        ArchitectureRoleText.Text = module.Role;
        ArchitectureDescriptionText.Text = module.Description;
        ArchitectureFilesGrid.ItemsSource = module.SourceFiles;
    }
    private void ClearLog_Click(object sender, RoutedEventArgs e) => LogTextBox.Clear();
    private void AppendLog(string line) { LogTextBox.AppendText(line + Environment.NewLine); LogTextBox.ScrollToEnd(); }

    private void OpenOutput_Click(object sender, RoutedEventArgs e)
    {
        if (_outputPath is null || !Directory.Exists(_outputPath)) return;
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_outputPath}\"") { UseShellExecute = true });
    }

    private void About_Click(object sender, RoutedEventArgs e) => MessageBox.Show(this,
        "LG Firmware Explorer 2.3\n\nExtraction et analyse guidées des firmwares LG.\nInterface en lecture seule pour epk2extract 4.8.\nMoteur distribué sous GNU GPL version 2.",
        "À propos", MessageBoxButton.OK, MessageBoxImage.Information);
    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_DragOver(object sender, DragEventArgs e) { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; }
    private void Window_Drop(object sender, DragEventArgs e) { if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files && File.Exists(files[0])) LoadFirmware(files[0]); }

    private static bool DirectoryHasContent(string path)
    {
        try { return Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any(); }
        catch { return false; }
    }

    private static string GetAvailableOutputPath(string basePath)
    {
        var parent = System.IO.Path.GetDirectoryName(basePath)!;
        var name = System.IO.Path.GetFileName(basePath);
        var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var candidate = System.IO.Path.Combine(parent, $"{name}_{stamp}");
        var suffix = 2;
        while (Directory.Exists(candidate)) candidate = System.IO.Path.Combine(parent, $"{name}_{stamp}_{suffix++}");
        return candidate;
    }

    private static bool HasRecommendedFreeSpace(string outputPath, long sourceLength)
    {
        try
        {
            var root = System.IO.Path.GetPathRoot(System.IO.Path.GetFullPath(outputPath));
            return root is null || new DriveInfo(root).AvailableFreeSpace >= sourceLength * 6;
        }
        catch { return true; }
    }

    private static string FormatSize(long bytes)
    {
        string[] units = ["o", "Ko", "Mo", "Go", "To"];
        double size = bytes;
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1) { size /= 1024; unit++; }
        return $"{size:0.##} {units[unit]}";
    }
}
