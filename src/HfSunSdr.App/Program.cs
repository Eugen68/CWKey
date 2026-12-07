// HF-Sun-SDR — decodificatore e keyer CW per SunSDR2 DX via TCI
// Copyright (C) 2026 IZ0JNY
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace HfSunSdr.App
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            // un errore all'avvio (per esempio su macOS) finisce nel registro Documenti/CWKey/cwkey-log.txt
            AppDomain.CurrentDomain.UnhandledException += (_, e) => Engine.LogToFile("ERRORE: " + e.ExceptionObject);
            // anche gli errori dei lavori in sottofondo (collegamento, skimmer, aggiornamenti) finiscono nel registro
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, e) => { Engine.LogToFile("ERRORE in sottofondo: " + e.Exception); e.SetObserved(); };
            Engine.LogToFile("Avvio · " + Engine.SystemLine());
            try { BuildAvaloniaApp().StartWithClassicDesktopLifetime(args); }
            catch (Exception ex) { Engine.LogToFile("ERRORE all'avvio: " + ex); throw; }
        }

        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
    }

    public sealed class App : Application
    {
        public override void Initialize()
        {
            // nome nella barra dei menu del Mac (senza: «Avalonia Application»)
            Name = HfSunSdr.Brand.Name;
            Styles.Add(new FluentTheme());
            RequestedThemeVariant = ThemeVariant.Dark;
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
            {
                // un errore nell'interfaccia si registra e il programma resta aperto
                Avalonia.Threading.Dispatcher.UIThread.UnhandledException += (_, e) => { Engine.LogToFile("ERRORE nell'interfaccia: " + e.Exception); e.Handled = true; };
                var s = Settings.AppSettings.Load();
                Lang.Init(s.Language);
                s.LocalizeMacroNames();
                d.MainWindow = new MainWindow(s);
            }
            base.OnFrameworkInitializationCompleted();
        }
    }
}
