using System.Collections.Generic;

namespace SkyrimAutoDiag
{
    public enum AppLanguage { German, English }

    public static class LocalizationService
    {
        public static AppLanguage CurrentLanguage { get; set; } = AppLanguage.German;

        private static readonly Dictionary<string, (string De, string En)> _strings = new()
        {
            ["Btn_Launch"] = ("Skyrim AE (SKSE) starten & überwachen", "Launch & Monitor Skyrim AE (SKSE)"),
            ["Btn_BuildPatch"] = ("Kompatibilitäts-Patch & SPID erstellen", "Build Compatibility Patch & SPID"),
            ["Btn_ScanSkse"] = ("SKSE, ESL & Load Order prüfen", "Scan SKSE, ESL & Load Order"),
            ["Btn_FixEsl"] = ("Veraltete ESL-Header (< 1.71) reparieren", "Fix Outdated ESL Headers (< 1.71)"),
            ["Btn_CopyDiscord"] = ("Bericht für Discord / Reddit kopieren", "Copy Report for Discord / Reddit"),
            ["Btn_SaveConfig"] = ("Einstellungen dauerhaft speichern", "Save Configuration Permanently"),
            ["Btn_AutoDetect"] = ("🔍 Pfade automatisch suchen", "🔍 Auto-Detect Paths"),
            ["Btn_OpenStudio"] = ("🔑 API Key in Studio erstellen", "🔑 Create API Key in Studio"),
            ["Btn_TestApi"] = ("🔌 API & Modell testen", "🔌 Test API & Model"),
                        ["Feat9_Title"] = (
                "\U0001F4DD 9. Integrierter INI- & Config-Editor",
                "\U0001F4DD 9. Integrated INI & Config Editor"
            ),
            ["Feat9_Desc"] = (
                "Listet automatisch alle wichtigen Skyrim-, SKSE-, Plugin- und ENB-Konfigurationsdateien (inkl. EngineFixes.toml & SSEDisplayTweaks.ini) auf, bietet eine Live-Parameter-Suche mit Zeilensprung und erstellt vor jedem Speichern (BOM-frei) ein automatisches Backup.",
                "Automatically lists all essential Skyrim, SKSE, plugin, and ENB config files (including EngineFixes.toml & SSEDisplayTweaks.ini), features live parameter search with line-jump, and creates an automatic backup before every BOM-free save."
            ),
                        ["Feat10_Title"] = (
                "\U0001F9E9 10. Automatischer Synthesis-Patcher (Universal & Selbstheilend)",
                "\U0001F9E9 10. Automated Synthesis Auto-Config (Universal & Self-Healing)"
            ),
            ["Feat10_Desc"] = (
                "Erkennt beim Start von Synthesis automatisch alle aktiven Plugins (.esp/.esm/.esl) und SKSE-DLLs jeder Modliste, gleicht sie per 2-Stufen-Matching gegen die offizielle Skyrim-Synthesis-Registry ab, pr\u00FCft jedes GitHub-Repository live (HTTP 200), repariert defekte URLs/.csproj-Pfade und setzt den Versionsabgleich automatisch auf 'Match'.",
                "Automatically scans all active plugins (.esp/.esm/.esl) and SKSE DLLs of any load order before launching Synthesis, matches them in two stages against the official Skyrim Synthesis Registry, live-verifies every GitHub repository (HTTP 200), self-heals broken URLs/.csproj paths, and sets versioning to 'Match'."
            ),
            ["Tab_Overview"] = ("🏠 Übersicht", "🏠 Overview"),
            ["Tab_Diagnostics"] = ("🩺 Diagnose & Lösungen", "🩺 Diagnostics & Solutions"),
            ["Tab_Settings"] = ("⚙️ Konfiguration & Pfade", "⚙️ Configuration & Paths"),
            ["Tab_WebSearch"] = ("🌐 Online-Lösungssuche", "🌐 Online Solution Finder"),
            ["Tab_Manual"] = ("📘 Benutzerhandbuch", "📘 User Manual"),
            ["Header_Tools"] = ("Modding-Tools & Reparatur", "Modding Tools & Repair"),
            ["Header_Report"] = ("Diagnose-Bericht & Schritt-für-Schritt-Lösungen", "Diagnostic Report & Step-by-Step Solutions"),
            ["Header_Settings"] = ("Programm-, KI- & Tool-Konfiguration", "Application, AI & Tool Configuration"),
            ["Header_WebSearch"] = ("Online-Lösungssuche (Reddit, Nexus, Step Guides & Foren)", "Online Solution Finder (Reddit, Nexus, Step Guides & Forums)"),
            ["Header_Manual"] = ("Interaktives Benutzerhandbuch & Tool-Workflows", "Interactive User Manual & Tool Workflows"),
            ["Chk_OfflineMode"] = ("Reiner Offline-Modus (Windows-OCR & lokale Crash-Datenbank ohne Gemini API nutzen)", "Pure Offline Mode (Use Windows OCR & local crash database without Gemini API)"),
            ["Chk_SpidExport"] = ("Beim Patchen zusätzlich SPID-Verteilungsdatei (_DISTR.ini) generieren", "Also generate SPID distribution file (_DISTR.ini) when building patch"),
            ["Lbl_ModelSelect"] = ("Gemini KI-Modell auswählen (Empfohlen: gemini-3-flash-preview):", "Select Gemini AI Model (Recommended: gemini-3-flash-preview):"),
            ["Status_Ready"] = ("Bereit.", "Ready."),
            ["Status_Running"] = ("Skyrim AE läuft... Drücke deinen Hotkey im Spiel bei geöffneter Konsole für Bug-Screenshots.", "Skyrim AE is running... Press your hotkey in-game with open console for bug screenshots."),
            ["Status_Analyzing"] = ("Analysiere Sitzungsdaten, Crash-Logs & Screenshots...", "Analyzing session data, crash logs & screenshots..."),
            ["Status_ConfigSaved"] = ("Konfiguration erfolgreich in config.json gespeichert.", "Configuration successfully saved to config.json."),
            ["Patch_Success"] = ("AutoDiagPatch.esp erfolgreich am Ende der Load Order erstellt.", "AutoDiagPatch.esp successfully built at the end of the load order."),
            ["App_ErrorTitle"] = ("SkyrimAutoDiag - Hinweis", "SkyrimAutoDiag - Notice"),
            ["App_ErrorBody"] = ("Ein Fehler ist aufgetreten (Programm bleibt geöffnet):\n\n{0}", "An error occurred (the program stays open):\n\n{0}")
        };

        public static string Get(string key) =>
            _strings.TryGetValue(key, out var val)
                ? (CurrentLanguage == AppLanguage.German ? val.De : val.En)
                : key;

        public static string GetGeminiLanguageInstruction() =>
            CurrentLanguage == AppLanguage.German
                ? "Antworte komplett auf DEUTSCH. Behalte jedoch gängige Skyrim-Modding-Fachbegriffe (wie FormID, Load Order, Black Face Bug, FaceGen, Crash Logger, SSEEdit) bei."
                : "Respond entirely in ENGLISH using standard Skyrim modding terminology.";
    }
}