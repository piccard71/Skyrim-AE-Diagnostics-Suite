using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Media;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Input;

namespace SkyrimAutoDiag
{
    public class ManualSection : INotifyPropertyChanged
    {
        public string CategoryBadge { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public List<string> Steps { get; set; } = new();
        public List<string> Details => Steps;
        public string ProTip { get; set; } = string.Empty;

        private bool _isExpanded;
        public bool IsExpanded
        {
            get => _isExpanded;
            set { _isExpanded = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsExpanded))); }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    public class MainViewModel : INotifyPropertyChanged
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        public AppConfig Config { get; } = AppConfig.LoadOrCreate();
        public ObservableCollection<DiagnosedIssue> DetectedIssues { get; } = new();
        public ObservableCollection<ManualSection> FilteredManualSections { get; } = new();
        public ObservableCollection<WebSearchResultItem> WebSearchResults { get; } = new();

        public List<string> AvailableGeminiModels => GeminiDiagnosticsService.AvailableModels;

        public event Action? HotkeyChanged;
        public event PropertyChangedEventHandler? PropertyChanged;

        private readonly List<string> _shots = new();
        private readonly SkseAndPluginScanner _scanner = new();
        private readonly CompatibleSkyrimPatcher _patcher = new();
        private readonly SynthesisAutoConfigService _synthesisAutoConfig = new();
        private readonly NexusFeaturesService _nexus = new();
        private readonly BackupAndReportService _backupAndReport = new();
        private readonly WebSolutionSearchService _webSearch = new();
        private List<ManualChapterEntry> _loadedManualEntries = new();
        private DiagnosticReport? _lastReport;

        public ICommand LaunchSkyrimCommand { get; }
        public ICommand BuildCompatiblePatchCommand { get; }
        public ICommand RunPreFlightScanCommand { get; }
        public ICommand FixEslHeadersCommand { get; }
        public ICommand CopyDiscordReportCommand { get; }
        public ICommand LaunchToolCommand { get; }
        public ICommand OpenInSseEditCommand { get; }
        public ICommand SaveConfigCommand { get; }
        public ICommand BrowsePathCommand { get; }
        public ICommand AutoDetectPathsCommand { get; }
        public ICommand OpenGeminiStudioCommand { get; }
        public ICommand TestGeminiApiCommand { get; }
        public ICommand OpenFolderCommand { get; }
        public ICommand AnalyzeScreenshotsCommand { get; }
        public ICommand ExecuteWebSearchCommand { get; }
        public ICommand SearchIssueOnlineCommand { get; }
        public ICommand OpenWebUrlCommand { get; }

        public MainViewModel()
        {
            LaunchSkyrimCommand = new RelayCommand(async _ => await LaunchSkyrimAsync());
            BuildCompatiblePatchCommand = new RelayCommand(async _ => await BuildPatchAsync());
            RunPreFlightScanCommand = new RelayCommand(async _ => await PreFlightScanAsync());
            FixEslHeadersCommand = new RelayCommand(async _ => await FixEslHeadersAsync());
            CopyDiscordReportCommand = new RelayCommand(_ => CopyDiscordReport());
            LaunchToolCommand = new RelayCommand(async p => await LaunchToolAsync(p as string));
            OpenInSseEditCommand = new RelayCommand(p => OpenSseEdit(p as string));
            SaveConfigCommand = new RelayCommand(_ => SaveConfig());
            BrowsePathCommand = new RelayCommand(p => BrowsePath(p as string));
            AutoDetectPathsCommand = new RelayCommand(_ => AutoDetectPaths());
            OpenGeminiStudioCommand = new RelayCommand(_ => OpenGeminiStudio());
            TestGeminiApiCommand = new RelayCommand(async _ => await TestGeminiApiAsync());
            OpenFolderCommand = new RelayCommand(p => OpenFolder(p as string));
            AnalyzeScreenshotsCommand = new RelayCommand(async _ => await AnalyzeSavedScreenshotsAsync());
            ExecuteWebSearchCommand = new RelayCommand(async _ => await ExecuteWebSearchAsync());
            SearchIssueOnlineCommand = new RelayCommand(async p => await SearchIssueOnlineAsync(p as DiagnosedIssue));
            OpenWebUrlCommand = new RelayCommand(p => OpenWebUrl(p as string));

            // Restore persisted UI language before the UI is built
            _langIndex = string.Equals(Config.Language, "En", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            LocalizationService.CurrentLanguage = _langIndex == 1 ? AppLanguage.English : AppLanguage.German;

            RebuildManualSections();
        }

        private int _selectedTabIndex;
        public int SelectedTabIndex { get => _selectedTabIndex; set { _selectedTabIndex = value; Notify(); } }

        public string GeminiApiKey { get => Config.GeminiApiKey; set { Config.GeminiApiKey = value; Notify(); } }
        public string SelectedGeminiModel { get => Config.SelectedGeminiModel; set { Config.SelectedGeminiModel = value; Notify(); } }
        public bool UseOfflineModeOnly { get => Config.UseOfflineModeOnly; set { Config.UseOfflineModeOnly = value; Notify(); } }
        public bool GenerateSpidIni { get => Config.GenerateSpidIni; set { Config.GenerateSpidIni = value; Notify(); } }
        public string SkyrimRootPath { get => Config.SkyrimRootPath; set { Config.SkyrimRootPath = value; Notify(); } }
        public string SseEditExePath { get => Config.SseEditExePath; set { Config.SseEditExePath = value; Notify(); } }
        public string WryeBashExePath { get => Config.WryeBashExePath; set { Config.WryeBashExePath = value; Notify(); } }
        public string LootExePath { get => Config.LootExePath; set { Config.LootExePath = value; Notify(); } }
        public string SynthesisExePath { get => Config.SynthesisExePath; set { Config.SynthesisExePath = value; Notify(); } }
        public string PandoraExePath { get => Config.PandoraExePath; set { Config.PandoraExePath = value; Notify(); } }
        public string BodySlideExePath { get => Config.BodySlideExePath; set { Config.BodySlideExePath = value; Notify(); } }
        public string BethIniExePath { get => Config.BethIniExePath; set { Config.BethIniExePath = value; Notify(); } }

        public string ScreenshotHotkey
        {
            get => Config.ScreenshotHotkey;
            set { Config.ScreenshotHotkey = value; Notify(); Notify(nameof(HotkeyHintText)); HotkeyChanged?.Invoke(); }
        }

        private int _langIndex;
        public int SelectedLanguageIndex
        {
            get => _langIndex;
            set
            {
                _langIndex = value;
                LocalizationService.CurrentLanguage = value == 0 ? AppLanguage.German : AppLanguage.English;
                Config.Language = value == 0 ? "De" : "En";
                Config.Save();
                RebuildManualSections();
                Notify(string.Empty);
            }
        }

        public string LaunchBtnText => LocalizationService.Get("Btn_Launch");
        public string BuildPatchBtnText => LocalizationService.Get("Btn_BuildPatch");
        public string ScanSkseBtnText => LocalizationService.Get("Btn_ScanSkse");
        public string FixEslBtnText => LocalizationService.Get("Btn_FixEsl");
        public string CopyDiscordBtnText => LocalizationService.Get("Btn_CopyDiscord");
        public string SaveConfigBtnText => LocalizationService.Get("Btn_SaveConfig");
        public string AutoDetectBtnText => LocalizationService.Get("Btn_AutoDetect");
        public string OpenStudioBtnText => LocalizationService.Get("Btn_OpenStudio");
        public string BtnOpenStudioText => OpenStudioBtnText;
        public string TestApiBtnText => LocalizationService.Get("Btn_TestApi");
        public string TabOverviewText => LocalizationService.Get("Tab_Overview");
        public string TabDiagnosticsText => LocalizationService.Get("Tab_Diagnostics");
        public string TabSettingsText => LocalizationService.Get("Tab_Settings");
        public string TabWebSearchText => LocalizationService.Get("Tab_WebSearch");
        public string TabManualText => LocalizationService.Get("Tab_Manual");
        public string ToolsHeaderText => LocalizationService.Get("Header_Tools");
        public string ReportHeaderText => LocalizationService.Get("Header_Report");
        public string SettingsHeaderText => LocalizationService.Get("Header_Settings");
        public string WebSearchHeaderText => LocalizationService.Get("Header_WebSearch");
        public string ManualHeaderText => LocalizationService.Get("Header_Manual");
        public string OfflineModeChkText => LocalizationService.Get("Chk_OfflineMode");
        public string SpidExportChkText => LocalizationService.Get("Chk_SpidExport");
        public string ModelSelectLabelText => LocalizationService.Get("Lbl_ModelSelect");

        private bool IsDe => LocalizationService.CurrentLanguage == AppLanguage.German;

        public string SubtitleText => IsDe
            ? "Automatische CTD-Analyse, MIC-Screenshots, Offline-OCR & Auto-Patcher"
            : "Automated CTD Analysis, MIC Screenshots, Offline OCR & Auto-Patcher";

        public string HotkeyHintText => IsDe
            ? $"In-Game Tipp: Konsole (^) öffnen, Objekt anklicken und [{ScreenshotHotkey}] drücken."
            : $"In-Game Tip: Open console (^), click object, and press [{ScreenshotHotkey}].";

        public string OverviewTitleText => IsDe
            ? "Willkommen im Skyrim AE Diagnostics & Auto-Patch Hub"
            : "Welcome to Skyrim AE Diagnostics & Auto-Patch Hub";

        public string OverviewDescText => IsDe
            ? "Dieses All-in-One-Werkzeug überwacht dein gemoddetes Skyrim AE im Hintergrund, liest In-Game-Screenshots der More Informative Console per Offline-OCR oder Gemini-KI aus, analysiert Crash-Logs und behebt Mod-Konflikte automatisch per Mutagen-Patch."
            : "This all-in-one utility monitors your modded Skyrim AE in the background, reads in-game More Informative Console screenshots via Offline OCR or Gemini AI, analyzes crash logs, and resolves mod conflicts automatically via Mutagen patch.";

        public string FeaturesHeaderText => IsDe ? "🔥 Die 8 Hauptfunktionen im Überblick" : "🔥 The 8 Core Features at a Glance";
        public string Feat1Title => IsDe ? "1. CTD & Crash-Logger Analyse" : "1. CTD & Crash Logger Analysis";
        public string Feat1Desc => IsDe ? "Wertet SKSE Crash-Logs (C++ Exceptions, Speicheradressen, Callstacks) sofort nach einem Absturz automatisch aus." : "Automatically evaluates SKSE crash logs (C++ exceptions, memory addresses, callstacks) right after a crash.";
        public string Feat2Title => IsDe ? "2. In-Game MIC Screenshot-OCR" : "2. In-Game MIC Screenshot OCR";
        public string Feat2Desc => IsDe ? "Drücke im Spiel F11 bei geöffneter Konsole: Liest BaseID, RefID und das letzte überschreibende Plugin direkt aus dem Bild aus." : "Press F11 in-game with open console: Extracts BaseID, RefID, and the last overriding plugin directly from the screenshot.";
        public string Feat3Title => IsDe ? "3. Mutagen Auto-Patcher & SPID" : "3. Mutagen Auto-Patcher & SPID";
        public string Feat3Desc => IsDe ? "Erstellt AutoDiagPatch.esp für NPC-FaceGen, Leveled Lists und Container inklusive optionaler SPID-_DISTR.ini." : "Builds AutoDiagPatch.esp for NPC FaceGen, Leveled Lists, and Containers including optional SPID _DISTR.ini.";
        public string Feat4Title => IsDe ? "4. ESL-Header 1.71 Upgrader" : "4. ESL Header 1.71 Upgrader";
        public string Feat4Desc => IsDe ? "Prüft und aktualisiert veraltete Plugins mit automatischem Backup, damit sie in aktuellen Skyrim AE Versionen nicht abstürzen." : "Scans and upgrades outdated plugins with automatic backup to prevent crashes in current Skyrim AE versions.";
        public string Feat5Title => IsDe ? "5. 100% Offline- & KI-Hybridmodus" : "5. 100% Offline & AI Hybrid Mode";
        public string Feat5Desc => IsDe ? "Funktioniert komplett ohne Internet über Windows-OCR & crash_rules.json oder optional mit Google Gemini." : "Works completely offline via Windows OCR & crash_rules.json or optionally with Google Gemini.";
        public string Feat6Title => IsDe ? "6. Pre-Flight SKSE & Savegame-Scanner" : "6. Pre-Flight SKSE & Savegame Scanner";
        public string Feat6Desc => IsDe ? "Findet inkompatible SKSE-DLLs, fehlende Master-Dateien und Papyrus-Skriptstaus noch vor dem Spielstart." : "Detects incompatible SKSE DLLs, missing masters, and Papyrus script lag before launching the game.";
        public string Feat7Title => IsDe ? "7. Online-Lösungssuche (Reddit/Nexus)" : "7. Online Solution Finder (Reddit/Nexus)";
        public string Feat7Desc => IsDe ? "Durchsucht bekannte Modding-Datenbanken und Foren gezielt nach deinem Fehlercode oder schuldigen Plugin." : "Searches known modding databases and forums specifically for your error code or culprit plugin.";
        public string Feat8Title => IsDe ? "8. Direktstart aller Modding-Tools" : "8. Direct Launch for Modding Tools";
        public string Feat8Desc => IsDe ? "Startet SSEEdit (inkl. Quick Auto Clean), LOOT, Wrye Bash, Synthesis, Pandora, BodySlide und BethINI mit einem Klick." : "Launches SSEEdit (incl. Quick Auto Clean), LOOT, Wrye Bash, Synthesis, Pandora, BodySlide, and BethINI with one click.";
        public string Feat9Title => LocalizationService.Get("Feat9_Title");
        public string Feat9Desc => LocalizationService.Get("Feat9_Desc");
        public string Feat10Title => LocalizationService.Get("Feat10_Title");
        public string Feat10Desc => LocalizationService.Get("Feat10_Desc");

        public string GuideHeaderText => IsDe ? "🚀 Schnellstart in 4 Schritten" : "🚀 Quick Start in 4 Steps";
        public string GuideStep1Title => IsDe ? "Schritt 1: Pfade & API-Key konfigurieren" : "Step 1: Configure Paths & API Key";
        public string GuideStep1Text => IsDe ? "Öffne den Reiter 'Konfiguration & Pfade', klicke auf 'Pfade automatisch suchen' und erstelle dir optional über 'API Key in Studio erstellen' einen kostenlosen Gemini-Schlüssel." : "Open 'Configuration & Paths', click 'Auto-Detect Paths', and optionally create a free Gemini key via 'Create API Key in Studio'.";
        public string GuideStep2Title => IsDe ? "Schritt 2: Vorab-Check & Kompatibilitäts-Patch" : "Step 2: Pre-Flight Scan & Compatibility Patch";
        public string GuideStep2Text => IsDe ? "Klicke links auf 'SKSE, ESL & Load Order prüfen' sowie auf 'Kompatibilitäts-Patch & SPID erstellen', um Konflikte vor dem Spielstart zu bereinigen." : "Click 'Scan SKSE, ESL & Load Order' and 'Build Compatibility Patch & SPID' on the left to resolve conflicts before playing.";
        public string GuideStep3Title => IsDe ? "Schritt 3: Skyrim über den grünen Button starten" : "Step 3: Launch Skyrim via the Green Button";
        public string GuideStep3Text => IsDe ? "Starte Skyrim AE oben rechts. Das Tool überwacht SkyrimSE.exe im Hintergrund. Siehst du im Spiel einen Bug, öffne die Konsole (^), klicke das Objekt an und drücke F11." : "Launch Skyrim AE at the top right. The tool monitors SkyrimSE.exe in the background. If you spot a bug in-game, open console (^), click the object, and press F11.";
        public string GuideStep4Title => IsDe ? "Schritt 4: Diagnose-Bericht & Lösungen anwenden" : "Step 4: Apply Diagnostic Report & Solutions";
        public string GuideStep4Text => IsDe ? "Nach dem Beenden (oder einem CTD) springt das Programm automatisch in den Reiter 'Diagnose & Lösungen' und zeigt dir die Ursache samt 1-Klick-Reparatur an." : "After exiting (or a CTD), the app automatically switches to 'Diagnostics & Solutions' and presents the root cause with 1-click fixes.";

        private double _reportProgressValue;
        public double ReportProgressValue { get => _reportProgressValue; set { _reportProgressValue = value; Notify(); } }

        private string _reportProgressStatusText = "Bereit / Ready";
        public string ReportProgressStatusText { get => _reportProgressStatusText; set { _reportProgressStatusText = value; Notify(); } }

        private string _reportSummary = "Bereit. Starte einen Pre-Flight-Scan, wähle 'Screenshots jetzt auswerten' oder starte Skyrim AE.";
        public string ReportSummary { get => _reportSummary; set { _reportSummary = value; Notify(); } }

        private string _status = LocalizationService.Get("Status_Ready");
        public string CurrentStatusText { get => _status; set { _status = value; Notify(); } }

        private string _manualSearchQuery = string.Empty;
        public string ManualSearchQuery
        {
            get => _manualSearchQuery;
            set { _manualSearchQuery = value; Notify(); FilterManual(); }
        }

        private string _webSearchQuery = string.Empty;
        public string WebSearchQuery
        {
            get => _webSearchQuery;
            set { _webSearchQuery = value; Notify(); }
        }

        private void OpenGeminiStudio()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "https://aistudio.google.com/app/apikey",
                    UseShellExecute = true
                });
                CurrentStatusText = IsDe
                    ? "Google AI Studio wurde im Standardbrowser geöffnet."
                    : "Opened Google AI Studio in your default browser.";
            }
            catch (Exception ex)
            {
                CurrentStatusText = $"Browser-Fehler: {ex.Message}";
            }
        }

        private async Task TestGeminiApiAsync()
        {
            Config.Save();
            CurrentStatusText = IsDe ? "Teste Gemini API-Verbindung..." : "Testing Gemini API connection...";
            try
            {
                var service = new GeminiDiagnosticsService(Config.GeminiApiKey, Config.SelectedGeminiModel);
                var (ok, workingModel, msg) = await service.TestConnectionAsync();
                if (ok && !string.IsNullOrEmpty(workingModel))
                {
                    SelectedGeminiModel = workingModel;
                    Config.Save();
                }
                CurrentStatusText = msg;
                MessageBox.Show(msg, ok ? "Gemini API OK" : "Gemini API Fehler", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                CurrentStatusText = ex.Message;
            }
        }

        private void AutoDetectPaths()
        {
            int found = _nexus.AutoDetectPaths(Config);
            Notify(string.Empty);
            CurrentStatusText = IsDe
                ? $"Automatische Suche abgeschlossen ({found} Pfade erkannt und in config.json gespeichert)."
                : $"Auto-detection completed ({found} paths detected and saved to config.json).";
        }

        private void OpenFolder(string? folderType)
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string target = folderType switch
                {
                    "Reports" => _backupAndReport.ReportsFolderPath,
                    "Backup" => _backupAndReport.BackupFolderPath,
                    "Screenshots" => Path.Combine(baseDir, "Screenshots"),
                    "Database" => AppConfig.DatabaseFolderPath,
                    _ => baseDir
                };
                Directory.CreateDirectory(target);
                Process.Start(new ProcessStartInfo { FileName = target, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                CurrentStatusText = ex.Message;
            }
        }

        private void CopyDiscordReport()
        {
            try
            {
                string md = _nexus.BuildAnonymizedDiscordMarkdown(_lastReport, ReportSummary);
                Clipboard.SetText(md);
                CurrentStatusText = IsDe
                    ? "Bericht als Discord/Reddit-Markdown in die Zwischenablage kopiert!"
                    : "Report copied to clipboard as Discord/Reddit Markdown!";
            }
            catch (Exception ex)
            {
                CurrentStatusText = ex.Message;
            }
        }

        private void SaveConfig()
        {
            Config.Save();
            HotkeyChanged?.Invoke();
            CurrentStatusText = $"{LocalizationService.Get("Status_ConfigSaved")} [{ScreenshotHotkey}]";
        }

        private void BrowsePath(string? key)
        {
            if (key == "SkyrimRoot")
            {
                using var fd = new FolderBrowserDialog();
                if (fd.ShowDialog() == DialogResult.OK) { SkyrimRootPath = fd.SelectedPath; Config.Save(); }
                return;
            }
            using var ofd = new OpenFileDialog { Filter = "Exe (*.exe)|*.exe" };
            if (ofd.ShowDialog() != DialogResult.OK) return;
            switch (key)
            {
                case "SSEEdit": SseEditExePath = ofd.FileName; break;
                case "WryeBash": WryeBashExePath = ofd.FileName; break;
                case "LOOT": LootExePath = ofd.FileName; break;
                case "Synthesis": SynthesisExePath = ofd.FileName; break;
                case "Pandora": PandoraExePath = ofd.FileName; break;
                case "BodySlide": BodySlideExePath = ofd.FileName; break;
                case "BethINI": BethIniExePath = ofd.FileName; break;
            }
            Config.Save();
        }

        public void CaptureInGameMicScreenshot()
        {
            try
            {
                string shotsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Screenshots");
                Directory.CreateDirectory(shotsDir);
                string fileName = $"MIC_Shot_{DateTime.Now:yyyyMMdd_HHmmss}.png";
                string file = Path.Combine(shotsDir, fileName);

                var b = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
                using var bmp = new Bitmap(b.Width, b.Height);
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(b.Left, b.Top, 0, 0, b.Size);
                bmp.Save(file, ImageFormat.Png);

                if (!_shots.Contains(file))
                    _shots.Add(file);

                Console.Beep(880, 120);
                CurrentStatusText = IsDe
                    ? $"Screenshot #{_shots.Count} gespeichert ({fileName})!"
                    : $"Screenshot #{_shots.Count} saved ({fileName})!";
            }
            catch (Exception ex) { CurrentStatusText = ex.Message; }
        }

        private async Task AnalyzeSavedScreenshotsAsync()
        {
            SelectedTabIndex = 1;
            ReportProgressValue = 25;
            ReportProgressStatusText = IsDe ? "Lese Screenshots per OCR aus..." : "Reading screenshots via OCR...";

            string shotsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Screenshots");
            var allShots = Directory.Exists(shotsDir)
                ? Directory.GetFiles(shotsDir, "*.png").OrderByDescending(File.GetCreationTime).Take(10).ToList()
                : new List<string>();

            if (allShots.Count == 0)
            {
                ReportProgressValue = 0;
                CurrentStatusText = IsDe
                    ? $"Keine Screenshots in '{shotsDir}' gefunden. Drücke zuerst [{ScreenshotHotkey}]."
                    : $"No screenshots found in '{shotsDir}'. Press [{ScreenshotHotkey}] first.";
                return;
            }

            var rep = await _nexus.AnalyzeOfflineComprehensiveAsync("No CTD.", "Screenshot-OCR-Analyse", allShots, Config.SkyrimDataPath);
            _lastReport = rep;
            ReportSummary = rep.Summary;
            DetectedIssues.Clear();
            rep.DetectedIssues.ForEach(i => DetectedIssues.Add(i));
            ReportProgressValue = 100;
            ReportProgressStatusText = IsDe ? $"{allShots.Count} Screenshot(s) ausgewertet." : $"{allShots.Count} screenshot(s) analyzed.";
            CurrentStatusText = ReportProgressStatusText;
        }

        private async Task LaunchSkyrimAsync()
        {
            _shots.Clear();
            var start = DateTime.Now;
            if (!File.Exists(Config.SkseLoaderPath)) { CurrentStatusText = $"Missing: {Config.SkseLoaderPath}"; return; }

            try { _backupAndReport.CreatePreLaunchBackupZip(Config.SkyrimRootPath); } catch { }

            CurrentStatusText = LocalizationService.Get("Status_Running");
            try
            {
                var p = Process.Start(new ProcessStartInfo { FileName = Config.SkseLoaderPath, WorkingDirectory = Config.SkyrimRootPath });
                if (p != null) await p.WaitForExitAsync();

                await Task.Delay(2500);
                while (Process.GetProcessesByName("SkyrimSE").Length > 0)
                {
                    await Task.Delay(2000);
                }
            }
            catch (Exception ex) { CurrentStatusText = ex.Message; return; }

            SelectedTabIndex = 1;
            ReportProgressValue = 20;
            CurrentStatusText = LocalizationService.Get("Status_Analyzing");
            ReportProgressStatusText = CurrentStatusText;

            var log = Directory.Exists(Config.SkseLogFolder)
                ? new DirectoryInfo(Config.SkseLogFolder).GetFiles("crash-*.log").Where(f => f.CreationTime >= start).OrderByDescending(f => f.CreationTime).FirstOrDefault()
                : null;

            string excerpt = log != null ? string.Join("\n", (await File.ReadAllLinesAsync(log.FullName)).Take(130)) : "No CTD.";
            var scan = _scanner.ScanEnvironment(Config.SkyrimRootPath, Config.SkseLogFile);
            string combinedWarnings = scan.ToFormattedSummary() + "\n--- PAPYRUS LOG ---\n" + _scanner.AnalyzePapyrusLog();

            try
            {
                DiagnosticReport? rep = null;
                if (!Config.UseOfflineModeOnly && !string.IsNullOrWhiteSpace(Config.GeminiApiKey) && !Config.GeminiApiKey.Contains("DEIN_GEMINI"))
                {
                    ReportProgressValue = 50;
                    string localContext = await _nexus.BuildLocalPreAnalysisContextForGeminiAsync(excerpt, _shots, Config.SkyrimDataPath);
                    var gemini = new GeminiDiagnosticsService(Config.GeminiApiKey, Config.SelectedGeminiModel);
                    rep = await gemini.AnalyzeSessionAsync(excerpt, combinedWarnings + "\n" + localContext, _shots);
                }

                if (rep == null)
                {
                    ReportProgressValue = 75;
                    rep = await _nexus.AnalyzeOfflineComprehensiveAsync(excerpt, combinedWarnings, _shots, Config.SkyrimDataPath);
                }

                _lastReport = rep;
                ReportSummary = rep.Summary;
                DetectedIssues.Clear();
                rep.DetectedIssues.ForEach(i => DetectedIssues.Add(i));
                try { _backupAndReport.GenerateBilingualHtmlReports(rep, combinedWarnings, _shots); } catch { }

                ReportProgressValue = 100;
                ReportProgressStatusText = LocalizationService.Get("Status_Ready");
                CurrentStatusText = LocalizationService.Get("Status_Ready");
            }
            catch (Exception ex)
            {
                ReportProgressValue = 0;
                CurrentStatusText = ex.Message;
            }
        }

        private async Task FixEslHeadersAsync()
        {
            try
            {
                ReportProgressValue = 30;
                CurrentStatusText = IsDe
                    ? "Prüfe und patche veraltete ESL-Header (< 1.71) im Hintergrund..."
                    : "Scanning and upgrading outdated ESL headers (< 1.71) in background...";
                ReportProgressStatusText = CurrentStatusText;

                int fixedCount = await Task.Run(() =>
                    _nexus.UpgradeOutdatedEslHeaders(Config.SkyrimDataPath, _backupAndReport.BackupFolderPath));

                ReportProgressValue = 100;
                CurrentStatusText = IsDe
                    ? $"{fixedCount} ESL-Plugins auf Header 1.71 aktualisiert (Backups im Ordner 'Backup')."
                    : $"{fixedCount} ESL plugins upgraded to header 1.71 (backups saved in 'Backup').";
                ReportProgressStatusText = CurrentStatusText;
            }
            catch (Exception ex)
            {
                ReportProgressValue = 0;
                CurrentStatusText = ex.Message;
            }
        }

        private async Task PreFlightScanAsync()
        {
            SelectedTabIndex = 1;
            ReportProgressValue = 25;
            CurrentStatusText = IsDe
                ? "Scanne SKSE-DLLs, ESL-Header, Savegame & Papyrus-Log..."
                : "Scanning SKSE DLLs, ESL headers, savegame & Papyrus log...";
            ReportProgressStatusText = CurrentStatusText;

            var (s, combined, rep) = await Task.Run(async () =>
            {
                var scanRes = _scanner.ScanEnvironment(Config.SkyrimRootPath, Config.SkseLogFile);
                string comb = scanRes.ToFormattedSummary() + "\n" + _scanner.AnalyzePapyrusLog();
                var offlineRep = await _nexus.AnalyzeOfflineComprehensiveAsync("No CTD.", comb, _shots, Config.SkyrimDataPath);
                return (scanRes, comb, offlineRep);
            });

            _lastReport = rep;
            ReportSummary = combined;
            DetectedIssues.Clear();
            _lastReport.DetectedIssues.ForEach(i => DetectedIssues.Add(i));
            try { _backupAndReport.GenerateBilingualHtmlReports(_lastReport, combined, _shots); } catch { }

            ReportProgressValue = 100;
            ReportProgressStatusText = s.IsHealthy
                ? "Scan: OK (100%)"
                : $"Errors: {s.Errors.Count}, Warnings: {s.Warnings.Count}";
            CurrentStatusText = ReportProgressStatusText;
        }

        private async Task BuildPatchAsync()
        {
            try
            {
                ReportProgressValue = 25;
                CurrentStatusText = IsDe
                    ? "Erstelle AutoDiagPatch.esp & SPID-Konfiguration (durchsuche Load Order & BSAs)..."
                    : "Building AutoDiagPatch.esp & SPID config (scanning Load Order & BSAs)...";
                ReportProgressStatusText = CurrentStatusText;

                int n = await Task.Run(() =>
                    _patcher.BuildCompatiblePatch(Config.SkyrimDataPath, Config.GenerateSpidIni));

                ReportProgressValue = 100;
                CurrentStatusText = $"{LocalizationService.Get("Patch_Success")} ({n} Records).";
                ReportProgressStatusText = CurrentStatusText;
            }
            catch (Exception ex)
            {
                ReportProgressValue = 0;
                CurrentStatusText = ex.Message;
            }
        }

        private async Task LaunchToolAsync(string? key)
        {
            if (key == "Synthesis")
            {
                if (string.IsNullOrWhiteSpace(Config.SynthesisExePath) || !File.Exists(Config.SynthesisExePath))
                {
                    CurrentStatusText = LocalizationService.CurrentLanguage == AppLanguage.German ? $"Synthesis nicht gefunden: {Config.SynthesisExePath}" : $"Synthesis not found: {Config.SynthesisExePath}";
                    return;
                }

                CurrentStatusText = LocalizationService.CurrentLanguage == AppLanguage.German
                    ? "Gleiche Modliste & SKSE-Plugins mit Synthesis-Datenbank ab..."
                    : "Matching load order & SKSE plugins against Synthesis registry...";

                string backupDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backup");
                var prepResult = await _synthesisAutoConfig.PrepareSynthesisPipelineAsync(Config, backupDir);
                CurrentStatusText = prepResult.Message;

                Process.Start(new ProcessStartInfo
                {
                    FileName = Config.SynthesisExePath,
                    WorkingDirectory = Path.GetDirectoryName(Config.SynthesisExePath),
                    UseShellExecute = false
                });
                return;
            }

            if (key == "SSEEditQuickClean" && File.Exists(Config.SseEditExePath))
            {
                Process.Start(new ProcessStartInfo { FileName = Config.SseEditExePath, Arguments = $"-quickautoclean -D:\"{Config.SkyrimDataPath}\"", UseShellExecute = true });
                return;
            }
            string? p = key switch { "SSEEdit" => Config.SseEditExePath, "WryeBash" => Config.WryeBashExePath, "LOOT" => Config.LootExePath, "Synthesis" => Config.SynthesisExePath, "Pandora" => Config.PandoraExePath, "BodySlide" => Config.BodySlideExePath, "BethINI" => Config.BethIniExePath, _ => null };
            if (!string.IsNullOrEmpty(p) && File.Exists(p)) Process.Start(new ProcessStartInfo { FileName = p, WorkingDirectory = Path.GetDirectoryName(p), UseShellExecute = true });
            else CurrentStatusText = $"Tool not found: {p}";
        }

        private void OpenSseEdit(string? plugin)
        {
            if (File.Exists(Config.SseEditExePath))
                Process.Start(new ProcessStartInfo { FileName = Config.SseEditExePath, Arguments = $"-D:\"{Config.SkyrimDataPath}\" \"{plugin}\"", UseShellExecute = true });
        }

        private async Task ExecuteWebSearchAsync()
        {
            if (string.IsNullOrWhiteSpace(WebSearchQuery)) return;
            CurrentStatusText = IsDe ? $"Suche online nach '{WebSearchQuery}'..." : $"Searching online for '{WebSearchQuery}'...";
            try
            {
                WebSearchResults.Clear();
                var methods = typeof(WebSolutionSearchService).GetMethods(BindingFlags.Public | BindingFlags.Instance);
                var searchMethod = methods.FirstOrDefault(m => m.Name.Contains("Search", StringComparison.OrdinalIgnoreCase));

                if (searchMethod != null)
                {
                    var paramInfos = searchMethod.GetParameters();
                    object?[] args = new object?[paramInfos.Length];
                    for (int i = 0; i < paramInfos.Length; i++)
                    {
                        var pType = paramInfos[i].ParameterType;
                        string pName = paramInfos[i].Name?.ToLowerInvariant() ?? "";
                        if (i == 0) args[i] = WebSearchQuery;
                        else if (pType == typeof(string) && pName.Contains("key")) args[i] = Config.GeminiApiKey;
                        else if (pType == typeof(string) && pName.Contains("model")) args[i] = Config.SelectedGeminiModel;
                        else if (pType == typeof(string)) args[i] = string.Empty;
                        else if (pType == typeof(bool)) args[i] = Config.UseOfflineModeOnly;
                        else if (pType == typeof(AppConfig)) args[i] = Config;
                        else args[i] = paramInfos[i].HasDefaultValue ? paramInfos[i].DefaultValue : null;
                    }

                    object? invokeResult = searchMethod.Invoke(_webSearch, args);
                    if (invokeResult is Task task)
                    {
                        await task.ConfigureAwait(true);
                        var resProp = task.GetType().GetProperty("Result");
                        invokeResult = resProp?.GetValue(task);
                    }

                    if (invokeResult is IEnumerable<WebSearchResultItem> directList)
                    {
                        foreach (var r in directList) WebSearchResults.Add(r);
                    }
                    else if (invokeResult != null)
                    {
                        var itemsProp = invokeResult.GetType().GetProperties()
                            .FirstOrDefault(p => typeof(IEnumerable<WebSearchResultItem>).IsAssignableFrom(p.PropertyType));
                        if (itemsProp?.GetValue(invokeResult) is IEnumerable<WebSearchResultItem> subList)
                        {
                            foreach (var r in subList) WebSearchResults.Add(r);
                        }
                    }
                }

                CurrentStatusText = IsDe ? $"{WebSearchResults.Count} Lösungsvorschläge gefunden." : $"{WebSearchResults.Count} solution entries found.";
            }
            catch (Exception ex)
            {
                CurrentStatusText = ex.Message;
            }
        }

        private async Task SearchIssueOnlineAsync(DiagnosedIssue? issue)
        {
            if (issue == null) return;
            SelectedTabIndex = 4;
            WebSearchQuery = $"{issue.IssueType} {issue.CausingPlugin}".Trim();
            await ExecuteWebSearchAsync();
        }

        private void OpenWebUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); }
            catch (Exception ex) { CurrentStatusText = ex.Message; }
        }

        private void RebuildManualSections()
        {
            _loadedManualEntries = UserManualService.LoadOrCreateManual();
            FilterManual();
        }

        private void FilterManual()
        {
            if (_loadedManualEntries.Count == 0)
                _loadedManualEntries = UserManualService.LoadOrCreateManual();

            string q = ManualSearchQuery?.Trim() ?? string.Empty;
            FilteredManualSections.Clear();

            foreach (var entry in _loadedManualEntries)
            {
                string badge = IsDe
                    ? (!string.IsNullOrWhiteSpace(entry.BadgeDe) ? entry.BadgeDe : entry.CategoryBadge)
                    : (!string.IsNullOrWhiteSpace(entry.BadgeEn) ? entry.BadgeEn : entry.CategoryBadge);
                if (string.IsNullOrWhiteSpace(badge))
                    badge = IsDe ? "HANDBUCH" : "MANUAL";

                string title = IsDe ? entry.TitleDe : entry.TitleEn;
                string summary = IsDe ? entry.SummaryDe : entry.SummaryEn;
                var steps = IsDe ? (entry.DetailsDe ?? new List<string>()) : (entry.DetailsEn ?? new List<string>());
                string proTip = IsDe ? entry.ProTipDe : entry.ProTipEn;

                if (!string.IsNullOrEmpty(q))
                {
                    bool hit = title.Contains(q, StringComparison.OrdinalIgnoreCase)
                               || summary.Contains(q, StringComparison.OrdinalIgnoreCase)
                               || badge.Contains(q, StringComparison.OrdinalIgnoreCase)
                               || proTip.Contains(q, StringComparison.OrdinalIgnoreCase)
                               || steps.Any(s => s.Contains(q, StringComparison.OrdinalIgnoreCase));
                    if (!hit) continue;
                }

                FilteredManualSections.Add(new ManualSection
                {
                    CategoryBadge = badge,
                    Title = title,
                    Summary = summary,
                    Steps = new List<string>(steps),
                    ProTip = proTip,
                    IsExpanded = !string.IsNullOrEmpty(q)
                });
            }
        }

        protected void Notify([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}