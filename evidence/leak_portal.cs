// VantaraOpsPortal.cs
// Vantara Industries — Plant Operations VDI
//
// Compile:
//   C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe ^
//     /target:winexe /optimize+ ^
//     /out:"C:\Program Files\Vantara\OperationsPortal\VantaraOpsPortal.exe" ^
//     /reference:PresentationFramework.dll ^
//     /reference:PresentationCore.dll ^
//     /reference:WindowsBase.dll ^
//     /reference:System.dll ^
//     /reference:System.Xaml.dll ^
//     /reference:System.Core.dll ^
//     VantaraOpsPortal.cs

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace VantaraOpsPortal
{
    public class App : Application
    {
        [STAThread]
        public static void Main() { new App().Run(new MainWindow()); }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  LIVE STATE — ticked every 2 seconds
    // ══════════════════════════════════════════════════════════════════════════
    static class Live
    {
        static readonly Random R = new Random();

        // CNC lines
        public static double[] SpindleRPM  = { 8420, 6200, 0,    7850 };
        public static double[] FeedRate    = { 42.1, 38.6, 0,    44.8 };
        public static double[] PartCount   = { 1842, 2105, 1690, 0    };
        public static double[] ToolWear    = { 34,   61,   0,    22   };
        public static bool[]   LineRunning = { true, true, false, true };

        // Coolant
        public static double[] PumpPSI  = { 42.1, 38.7, 0.0,  44.3 };
        public static double[] PumpFlow = { 4.2,  3.9,  0.0,  4.5  };
        public static bool[]   PumpOn   = { true, true, false, true };

        // Air
        public static double[] AirPSI = { 89.2, 91.0, 87.5, 0.0 };
        public static bool[]   AirOn  = { true, true, true, false };

        // HVAC
        public static double[] HvacTemp  = { 68.4, 70.1, 67.9 };
        public static double[] HvacSetpt = { 70.0, 70.0, 70.0 };
        public static bool[]   HvacOn    = { true, true, true  };

        // Valve
        public static bool[] ValveOpen = { true, true, false, true };

        // Scrolling machine log lines per line (ring buffer, newest first)
        public static List<string>[] MachineLogs = {
            new List<string>(), new List<string>(),
            new List<string>(), new List<string>()
        };

        static readonly string[][] LogTemplates = {
            // Line A
            new[]{
                "G00 X0 Y0 Z5.000", "M03 S{RPM}", "G01 Z-2.500 F{FEED}",
                "Coolant ON", "Tool T01 active — carbide end mill 1/2\"",
                "Part #{PART} cycle start", "X52.400 Y18.200 Z-2.500",
                "Part #{PART} cycle complete — OK", "Tool wear: {WEAR}%",
                "G28 Z0", "Spindle stop M05", "Next part loading..."
            },
            // Line B
            new[]{
                "Program: TI64-HYD-HSG-R2", "M03 S{RPM}", "G01 F{FEED}",
                "Coolant ON", "Part #{PART} start", "Boring cycle active",
                "Rough pass complete", "Finish pass X tolerance ±0.01mm",
                "Part #{PART} measured — PASS", "Tool wear: {WEAR}%",
                "Pallet exchange", "Ready for next cycle"
            },
            // Line C (idle)
            new[]{
                "Program halted — awaiting material", "Spindle OFFLINE",
                "Last part: #{PART}", "Coolant system standby",
                "Operator message: Ti-64 stock ETA Thursday",
                "Auto-resume disabled — manual restart required"
            },
            // Line D
            new[]{
                "Program: AL6061-RIB-PLT", "M03 S{RPM}", "G01 F{FEED}",
                "Coolant ON", "Part #{PART} cycle start",
                "Adaptive clearing pass 1/3", "Adaptive clearing pass 2/3",
                "Adaptive clearing pass 3/3", "Finish contour active",
                "Part #{PART} complete", "Tool wear: {WEAR}%", "Pallet exchange"
            }
        };

        static int[] _logPtr = { 0, 0, 0, 0 };

        public static void Tick()
        {
            for (int i = 0; i < 4; i++)
            {
                if (LineRunning[i])
                {
                    SpindleRPM[i] = Clamp(SpindleRPM[i] + (R.NextDouble()-0.5)*80, 5000, 12000);
                    FeedRate[i]   = Clamp(FeedRate[i]   + (R.NextDouble()-0.5)*1.2, 20, 80);
                    PartCount[i] += R.NextDouble() < 0.3 ? 1 : 0;
                    ToolWear[i]   = Clamp(ToolWear[i]   + R.NextDouble()*0.4, 0, 100);
                }
                if (PumpOn[i])
                {
                    PumpPSI[i]  = Clamp(PumpPSI[i]  + (R.NextDouble()-0.5)*0.6, 30, 60);
                    PumpFlow[i] = Clamp(PumpFlow[i]  + (R.NextDouble()-0.5)*0.1, 2, 7);
                }
                if (AirOn[i])
                    AirPSI[i] = Clamp(AirPSI[i] + (R.NextDouble()-0.5)*0.5, 70, 115);

                // Emit a log line for this machine
                var tmpl = LogTemplates[i];
                var raw  = tmpl[_logPtr[i] % tmpl.Length];
                var line = raw
                    .Replace("{RPM}",  ((int)SpindleRPM[i]).ToString())
                    .Replace("{FEED}", FeedRate[i].ToString("F1"))
                    .Replace("{PART}", ((int)PartCount[i]).ToString())
                    .Replace("{WEAR}", ((int)ToolWear[i]).ToString());
                MachineLogs[i].Insert(0, "[" + DateTime.Now.ToString("HH:mm:ss") + "]  " + line);
                if (MachineLogs[i].Count > 60) MachineLogs[i].RemoveAt(MachineLogs[i].Count-1);
                _logPtr[i]++;
            }
            for (int i = 0; i < 3; i++)
                if (HvacOn[i])
                    HvacTemp[i] = Clamp(HvacTemp[i] + (R.NextDouble()-0.5)*0.15, 60, 85);
        }

        static double Clamp(double v, double lo, double hi)
        { return v < lo ? lo : v > hi ? hi : v; }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  MAIN WINDOW
    // ══════════════════════════════════════════════════════════════════════════
    public class MainWindow : Window
    {
        // ── palette ───────────────────────────────────────────────────────────
        static SolidColorBrush C(string h)
        {
            h = h.TrimStart('#');
            return new SolidColorBrush(Color.FromRgb(
                Convert.ToByte(h.Substring(0,2),16),
                Convert.ToByte(h.Substring(2,2),16),
                Convert.ToByte(h.Substring(4,2),16)));
        }
        static readonly SolidColorBrush
            BG     = C("0A0F1E"), PANEL  = C("0F1A2E"), PANEL2 = C("162238"),
            BORDER = C("1E3A5F"), TEXT   = C("E2E8F0"), MUTED  = C("64748B"),
            ACCENT = C("0EA5E9"), GREEN  = C("22C55E"), YELLOW = C("F59E0B"),
            RED    = C("EF4444"), CYAN   = C("06B6D4"), MONO   = C("4ADE80");

        Grid            _root;
        Border          _content;
        TextBlock       _clock;
        DispatcherTimer _ticker;
        List<Button>    _navBtns = new List<Button>();
        Button          _activeNav;
        Action          _refresh;

        public MainWindow()
        {
            Title       = "Vantara Industries — Plant Operations VDI";
            WindowStyle = WindowStyle.None;
            WindowState = WindowState.Maximized;
            ResizeMode  = ResizeMode.NoResize;
            Topmost     = true;
            Background  = BG;
            Closing    += (s,e) => e.Cancel = true;
            KeyDown    += (s,e) =>
            {
                if (e.Key == Key.System && e.SystemKey == Key.F4) e.Handled = true;
                if (e.Key == Key.Escape)                          e.Handled = true;
                if (e.Key == Key.LWin || e.Key == Key.RWin)      e.Handled = true;
            };
            _root = new Grid();
            Content = _root;
            ShowLogin();
        }

        // ── LOGIN ─────────────────────────────────────────────────────────────
        void ShowLogin()
        {
            _root.Children.Clear();
            _root.Children.Add(new Border { Background = BG });

            var panel = new StackPanel
            {
                Width = 420, VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            var hdr = new Border { Background=PANEL, CornerRadius=new CornerRadius(8,8,0,0),
                Padding=new Thickness(32,24,32,24), BorderBrush=ACCENT,
                BorderThickness=new Thickness(1,1,1,0) };
            var hs = new StackPanel { HorizontalAlignment=HorizontalAlignment.Center };
            hs.Children.Add(T("VANTARA INDUSTRIES", 11, FontWeights.Bold, ACCENT, HorizontalAlignment.Center, new Thickness(0,0,0,4)));
            hs.Children.Add(T("Plant Operations VDI", 22, FontWeights.Black, TEXT, HorizontalAlignment.Center, new Thickness(0,0,0,2)));
            hs.Children.Add(T("Secure Remote Terminal  |  Plant 2 — CNC Division", 11, FontWeights.Normal, MUTED, HorizontalAlignment.Center, new Thickness(0)));
            hdr.Child = hs;

            var form = new Border { Background=PANEL2, CornerRadius=new CornerRadius(0,0,8,8),
                Padding=new Thickness(32,28,32,32), BorderBrush=BORDER,
                BorderThickness=new Thickness(1,0,1,1) };
            var fs = new StackPanel();
            var userBox = Field();
            var passBox = new PasswordBox { Height=40, FontSize=13,
                Padding=new Thickness(12,0,12,0), Background=C("1E293B"),
                Foreground=TEXT, BorderBrush=BORDER, BorderThickness=new Thickness(1),
                VerticalContentAlignment=VerticalAlignment.Center, Margin=new Thickness(0,0,0,16) };
            var errLbl = T("", 11, FontWeights.Normal, RED, HorizontalAlignment.Center, new Thickness(0,0,0,12));
            errLbl.Visibility = Visibility.Collapsed;

            var loginBtn = Btn("AUTHENTICATE", ACCENT, 42); loginBtn.FontSize = 13;
            loginBtn.Click += (s,e) =>
            {
                if (userBox.Text.Trim().ToLower() == "svc_vdi" && passBox.Password == "V@ntara#Ops1")
                    ShowShell();
                else { errLbl.Text = "Authentication failed — invalid credentials"; errLbl.Visibility = Visibility.Visible; }
            };
            passBox.KeyDown += (s,e) => { if (e.Key == Key.Return) loginBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); };

            fs.Children.Add(T("Username", 11, FontWeights.Normal, MUTED, HorizontalAlignment.Left, new Thickness(0,0,0,6)));
            fs.Children.Add(userBox);
            fs.Children.Add(T("Password", 11, FontWeights.Normal, MUTED, HorizontalAlignment.Left, new Thickness(0,0,0,6)));
            fs.Children.Add(passBox);
            fs.Children.Add(errLbl);
            fs.Children.Add(loginBtn);
            fs.Children.Add(T("This terminal is monitored. Unauthorised access will be logged and reported.",
                10, FontWeights.Normal, MUTED, HorizontalAlignment.Center, new Thickness(0,16,0,0)));
            form.Child = fs;
            panel.Children.Add(hdr); panel.Children.Add(form);
            _root.Children.Add(panel);
        }

        // ── SHELL ─────────────────────────────────────────────────────────────
        void ShowShell()
        {
            _root.Children.Clear();
            var outer = new Grid();
            outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });
            outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Top bar
            var topBar = new Border { Background=PANEL, BorderBrush=ACCENT, BorderThickness=new Thickness(0,0,0,1) };
            var tg = new Grid { Margin=new Thickness(16,0,16,0) };
            tg.ColumnDefinitions.Add(new ColumnDefinition());
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
            var tl = new StackPanel { Orientation=Orientation.Horizontal, VerticalAlignment=VerticalAlignment.Center };
            tl.Children.Add(new Ellipse { Width=8, Height=8, Fill=GREEN, Margin=new Thickness(0,0,10,0) });
            tl.Children.Add(T("VANTARA INDUSTRIES", 11, FontWeights.Bold, ACCENT, HorizontalAlignment.Left, new Thickness(0,0,12,0)));
            tl.Children.Add(T("|", 11, FontWeights.Normal, MUTED, HorizontalAlignment.Left, new Thickness(0,0,12,0)));
            tl.Children.Add(T("Plant Operations VDI  —  Plant 2", 11, FontWeights.Normal, MUTED, HorizontalAlignment.Left, new Thickness(0)));
            Grid.SetColumn(tl,0);
            var tr = new StackPanel { Orientation=Orientation.Horizontal, VerticalAlignment=VerticalAlignment.Center };
            _clock = T("", 11, FontWeights.Normal, MUTED, HorizontalAlignment.Right, new Thickness(0,0,20,0));
            var badge = new Border { Background=C("0EA5E920"), CornerRadius=new CornerRadius(3),
                Padding=new Thickness(10,3,10,3), BorderBrush=ACCENT, BorderThickness=new Thickness(1) };
            badge.Child = T("svc_vdi  |  VIEW+CTRL", 10, FontWeights.Normal, ACCENT, HorizontalAlignment.Center, new Thickness(0));
            tr.Children.Add(_clock); tr.Children.Add(badge);
            Grid.SetColumn(tr,1);
            tg.Children.Add(tl); tg.Children.Add(tr);
            topBar.Child = tg; Grid.SetRow(topBar,0);

            // Body
            var body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(200) });
            body.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetRow(body,1);

            var sb = new Border { Background=PANEL, BorderBrush=BORDER, BorderThickness=new Thickness(0,0,1,0) };
            var sbStack = new StackPanel { Margin=new Thickness(0,12,0,0) };
            sbStack.Children.Add(T("OPERATIONS", 9, FontWeights.Bold, MUTED, HorizontalAlignment.Left, new Thickness(16,0,0,8)));

            string[][] nav = {
                new[]{ "Overview",         "System Summary"   },
                new[]{ "Production",       "CNC Line Status"  },
                new[]{ "Coolant",          "Pumps & Pressure" },
                new[]{ "Air Systems",      "Compressors"      },
                new[]{ "Valves",           "Flow Control"     },
                new[]{ "HVAC",             "Climate Control"  },
                new[]{ "Alarms",           "Active Alerts"    },
                new[]{ "Access Log",       "Session History"  },
                new[]{ "Contact Support",  "Help & Helpdesk"  },
                new[]{ "Configuration",    "Settings & Info"  },
            };

            _content = new Border { Background=BG };
            Grid.SetColumn(_content,1);

            foreach (var n in nav)
            {
                var b = NavBtn(n[0], n[1]); string k = n[0];
                b.Click += (s,e) => Activate((Button)s, k);
                _navBtns.Add(b); sbStack.Children.Add(b);
            }
            sbStack.Children.Add(new Border { Height=1, Background=BORDER, Margin=new Thickness(16,12,16,12) });
            var logoutBtn = NavBtn("Logout","End Session");
            logoutBtn.Click += (s,e) => { if (_ticker != null) _ticker.Stop(); ShowLogin(); };
            sbStack.Children.Add(logoutBtn);
            sb.Child = sbStack; Grid.SetColumn(sb,0);
            body.Children.Add(sb); body.Children.Add(_content);
            outer.Children.Add(topBar); outer.Children.Add(body);
            _root.Children.Add(outer);

            _ticker = new DispatcherTimer { Interval=TimeSpan.FromSeconds(2) };
            _ticker.Tick += (s,e) => { Live.Tick(); _clock.Text=DateTime.Now.ToString("ddd  HH:mm:ss"); if (_refresh != null) _refresh(); };
            _clock.Text = DateTime.Now.ToString("ddd  HH:mm:ss");
            _ticker.Start();
            Activate(_navBtns[0], "Overview");
        }

        void Activate(Button btn, string key)
        {
            if (_activeNav != null)
            {
                _activeNav.Background = Brushes.Transparent;
                var sp = (StackPanel)_activeNav.Content;
                ((TextBlock)sp.Children[0]).Foreground = TEXT;
            }
            btn.Background = C("0EA5E915");
            ((TextBlock)((StackPanel)btn.Content).Children[0]).Foreground = ACCENT;
            _activeNav = btn; _refresh = null;
            switch (key)
            {
                case "Overview":      BuildOverview();      break;
                case "Production":    BuildProduction();    break;
                case "Coolant":       BuildCoolant();       break;
                case "Air Systems":   BuildAir();           break;
                case "Valves":        BuildValves();        break;
                case "HVAC":          BuildHvac();          break;
                case "Alarms":        BuildAlarms();        break;
                case "Access Log":      BuildAccessLog();       break;
                case "Contact Support": BuildContactSupport(); break;
                case "Configuration":   BuildConfiguration();  break;
            }
        }

        // ══════════════════════════════════════════════════════════════════════
        //  OVERVIEW
        // ══════════════════════════════════════════════════════════════════════
        void BuildOverview()
        {
            var scroll = Scroller(); var stack = new StackPanel { Margin=new Thickness(24) };
            stack.Children.Add(PHdr("System Overview","Plant 2 — CNC Division  |  Real-time Status"));
            stack.Children.Add(Sep());

            var banner = new Border { Background=C("052E16"), CornerRadius=new CornerRadius(6),
                Padding=new Thickness(16,10,16,10), BorderBrush=GREEN,
                BorderThickness=new Thickness(1), Margin=new Thickness(0,0,0,20) };
            var bs = new StackPanel { Orientation=Orientation.Horizontal };
            bs.Children.Add(new Ellipse { Width=10, Height=10, Fill=GREEN, Margin=new Thickness(0,0,10,0), VerticalAlignment=VerticalAlignment.Center });
            bs.Children.Add(T("ALL SYSTEMS OPERATIONAL  —  3 of 4 lines active  |  3 of 4 pumps online  |  2 active alarms",
                12, FontWeights.SemiBold, GREEN, HorizontalAlignment.Left, new Thickness(0)));
            banner.Child = bs; stack.Children.Add(banner);

            // KPI row — use TextBlock refs so Tick() can update them
            var kpiGrid = new UniformGrid { Rows=1, Columns=4, Margin=new Thickness(0,0,0,24) };
            var kpiParts = KpiLive("Parts Today","", CYAN);
            var kpiRPM   = KpiLive("Avg Spindle RPM","", GREEN);
            var kpiAlarm = KpiLive("Active Alarms","2", YELLOW);
            var kpiTool  = KpiLive("Avg Tool Wear","", YELLOW);
            kpiGrid.Children.Add(kpiParts.Item1);
            kpiGrid.Children.Add(kpiRPM.Item1);
            kpiGrid.Children.Add(kpiAlarm.Item1);
            kpiGrid.Children.Add(kpiTool.Item1);
            stack.Children.Add(kpiGrid);

            stack.Children.Add(SHdr("Recent Machine Events"));

            // Live event feed — a TextBlock we overwrite every tick
            var feedBorder = new Border { Background=C("0A0F1E"), CornerRadius=new CornerRadius(4),
                Padding=new Thickness(14,10,14,10), Margin=new Thickness(0,0,0,20),
                BorderBrush=BORDER, BorderThickness=new Thickness(1) };
            var feedTxt = new TextBlock { Foreground=MONO, FontFamily=new FontFamily("Consolas"),
                FontSize=11, TextWrapping=TextWrapping.Wrap };
            feedBorder.Child = feedTxt; stack.Children.Add(feedBorder);

            // Gauges
            stack.Children.Add(SHdr("Coolant Pressure — Quick View"));
            var gaugeRow = new UniformGrid { Rows=1, Columns=4, Margin=new Thickness(0,0,0,0) };
            for (int i = 0; i < 4; i++)
                gaugeRow.Children.Add(GaugeTile("PUMP-0" + (i+1), () => Live.PumpOn[i] ? Live.PumpPSI[i] : 0, 0, 70, "PSI", () => Live.PumpOn[i] ? GREEN : MUTED));
            stack.Children.Add(gaugeRow);

            scroll.Content = stack; _content.Child = scroll;

            _refresh = () =>
            {
                kpiParts.Item2.Text = ((int)(Live.PartCount[0]+Live.PartCount[1]+Live.PartCount[2]+Live.PartCount[3])).ToString("N0");
                kpiRPM.Item2.Text   = ((int)((Live.SpindleRPM[0]+Live.SpindleRPM[1]+Live.SpindleRPM[3])/3)).ToString("N0");
                kpiTool.Item2.Text  = ((Live.ToolWear[0]+Live.ToolWear[1]+Live.ToolWear[3])/3).ToString("F0")+"%";

                // Build feed from all machine logs interleaved
                var all = new List<string>();
                for (int i = 0; i < 4; i++)
                    foreach (var l in Live.MachineLogs[i].Take(4))
                        all.Add("CNC-0" + (i+1) + "  " + l);
                all.Sort((a,b) => string.Compare(b.Substring(7,8), a.Substring(7,8)));
                feedTxt.Text = string.Join("\n", all.Take(14));

                gaugeRow.InvalidateVisual();
            };
        }

        // ══════════════════════════════════════════════════════════════════════
        //  PRODUCTION — live CNC machine terminals
        // ══════════════════════════════════════════════════════════════════════
        void BuildProduction()
        {
            var scroll = Scroller(); var stack = new StackPanel { Margin=new Thickness(24) };
            stack.Children.Add(PHdr("Production","CNC Line Status & Machine Output"));
            stack.Children.Add(Sep());

            string[] names  = { "CNC-01  Line A  —  Al-7075 Aero Bracket Mk3",
                                 "CNC-02  Line B  —  Ti-64 Hydraulic Housing",
                                 "CNC-03  Line C  —  SS-316 Valve Body  (IDLE — awaiting stock)",
                                 "CNC-04  Line D  —  Al-6061 Rib Plate" };
            string[] wos    = { "WO-8841", "WO-8842", "WO-8843", "WO-8844" };
            string[] targets= { "2,000",   "2,100",   "2,000",   "1,800"   };

            var logBoxes  = new TextBlock[4];
            var statLabels= new TextBlock[4];
            var rpmLabels = new TextBlock[4];
            var wearLabels= new TextBlock[4];
            var partLabels= new TextBlock[4];

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                bool on = Live.LineRunning[idx];

                var card = new Border { Background=PANEL2, CornerRadius=new CornerRadius(6),
                    Margin=new Thickness(0,0,0,12), Padding=new Thickness(0),
                    BorderBrush=on?BORDER:C("3B1F1F"), BorderThickness=new Thickness(1) };

                // Card header
                var cardHdr = new Border { Background=on?PANEL:C("1A0A0A"),
                    CornerRadius=new CornerRadius(5,5,0,0), Padding=new Thickness(16,10,16,10) };
                var hg = new Grid();
                hg.ColumnDefinitions.Add(new ColumnDefinition());
                hg.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
                var hn = new StackPanel { Orientation=Orientation.Horizontal };
                hn.Children.Add(new Ellipse { Width=8, Height=8, Fill=on?GREEN:RED, Margin=new Thickness(0,0,8,0), VerticalAlignment=VerticalAlignment.Center });
                hn.Children.Add(T(names[idx], 12, FontWeights.Bold, TEXT, HorizontalAlignment.Left, new Thickness(0)));
                Grid.SetColumn(hn,0);
                statLabels[idx] = T(on?"● RUNNING":"● IDLE", 11, FontWeights.Bold, on?GREEN:RED, HorizontalAlignment.Right, new Thickness(0));
                Grid.SetColumn(statLabels[idx],1);
                hg.Children.Add(hn); hg.Children.Add(statLabels[idx]);
                cardHdr.Child = hg;

                // Card body — split: left stats + right terminal
                var bodyGrid = new Grid { Margin=new Thickness(0) };
                bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(220) });
                bodyGrid.ColumnDefinitions.Add(new ColumnDefinition());

                // Left — stats
                var stats = new StackPanel { Margin=new Thickness(16,12,0,12) };
                stats.Children.Add(StatRow("Work Order", wos[idx]));
                stats.Children.Add(StatRow("Target",     targets[idx] + " pcs"));
                partLabels[idx] = StatValueLabel();
                stats.Children.Add(StatRowWithLabel("Parts Made", partLabels[idx]));
                rpmLabels[idx]  = StatValueLabel();
                stats.Children.Add(StatRowWithLabel("Spindle RPM", rpmLabels[idx]));
                wearLabels[idx] = StatValueLabel();
                stats.Children.Add(StatRowWithLabel("Tool Wear", wearLabels[idx]));
                stats.Children.Add(StatRow("Feed Rate", on ? Live.FeedRate[idx].ToString("F1")+" mm/min" : "—"));

                // Toggle button
                var togBtn = Btn(on?"EMERGENCY STOP":"START LINE", on?RED:GREEN, 30);
                togBtn.Width=160; togBtn.Margin=new Thickness(0,12,0,0);
                togBtn.Click += (s,e) =>
                {
                    Live.LineRunning[idx] = !Live.LineRunning[idx];
                    if (!Live.LineRunning[idx]) { Live.SpindleRPM[idx]=0; Live.FeedRate[idx]=0; }
                    else { Live.SpindleRPM[idx]=6000+new Random().NextDouble()*4000; }
                    BuildProduction();
                };
                stats.Children.Add(togBtn);
                Grid.SetColumn(stats,0);

                // Right — machine terminal (scrolling G-code / log output)
                var terminal = new Border { Background=C("050A14"), Margin=new Thickness(8,8,8,8),
                    CornerRadius=new CornerRadius(4), Padding=new Thickness(10) };
                logBoxes[idx] = new TextBlock { Foreground=MONO, FontFamily=new FontFamily("Consolas"),
                    FontSize=10, TextWrapping=TextWrapping.Wrap, VerticalAlignment=VerticalAlignment.Top };
                logBoxes[idx].Text = on
                    ? string.Join("\n", Live.MachineLogs[idx].Take(12))
                    : "MACHINE HALTED\nAwaiting operator restart\n\n> _";
                var termScroll = new ScrollViewer { VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,
                    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled, MaxHeight=220 };
                termScroll.Content = logBoxes[idx];
                terminal.Child = termScroll;
                Grid.SetColumn(terminal,1);

                bodyGrid.Children.Add(stats); bodyGrid.Children.Add(terminal);

                var cardStack = new StackPanel();
                cardStack.Children.Add(cardHdr); cardStack.Children.Add(bodyGrid);
                card.Child = cardStack;
                stack.Children.Add(card);
            }

            scroll.Content = stack; _content.Child = scroll;

            _refresh = () =>
            {
                for (int i = 0; i < 4; i++)
                {
                    bool on = Live.LineRunning[i];
                    partLabels[i].Text = ((int)Live.PartCount[i]).ToString("N0") + " pcs";
                    rpmLabels[i].Text  = on ? ((int)Live.SpindleRPM[i]).ToString("N0") + " RPM" : "—";
                    wearLabels[i].Text = on ? Live.ToolWear[i].ToString("F0") + "%" : "—";
                    if (on && logBoxes[i] != null)
                        logBoxes[i].Text = string.Join("\n", Live.MachineLogs[i].Take(12));
                }
            };
        }

        // ══════════════════════════════════════════════════════════════════════
        //  COOLANT
        // ══════════════════════════════════════════════════════════════════════
        void BuildCoolant()
        {
            var scroll = Scroller(); var stack = new StackPanel { Margin=new Thickness(24) };
            stack.Children.Add(PHdr("Coolant System","Pump Control & Pressure Monitoring"));
            stack.Children.Add(Sep());

            string[] names = { "PUMP-01 — Line A CNC", "PUMP-02 — Line B CNC",
                                "PUMP-03 — Line C CNC  (OFFLINE)", "PUMP-04 — Line D CNC" };
            var psiLabels  = new TextBlock[4];
            var flowLabels = new TextBlock[4];
            var gaugeHosts = new StackPanel[4];

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var card = DevCard();
                var cg = new Grid();
                cg.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(240) });
                cg.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(130) });
                cg.ColumnDefinitions.Add(new ColumnDefinition());

                var left = new StackPanel { Margin=new Thickness(0,0,20,0), VerticalAlignment=VerticalAlignment.Center };
                left.Children.Add(T(names[idx], 13, FontWeights.Bold, TEXT, HorizontalAlignment.Left, new Thickness(0,0,0,4)));
                left.Children.Add(T(Live.PumpOn[idx]?"● RUNNING":"● OFFLINE", 11, FontWeights.Bold,
                    Live.PumpOn[idx]?GREEN:RED, HorizontalAlignment.Left, new Thickness(0,0,0,12)));
                var togBtn = Btn(Live.PumpOn[idx]?"SHUT DOWN":"START PUMP", Live.PumpOn[idx]?RED:GREEN, 30);
                togBtn.Width=130;
                togBtn.Click += (s,e) => { Live.PumpOn[idx]=!Live.PumpOn[idx]; if(!Live.PumpOn[idx]){Live.PumpPSI[idx]=0;Live.PumpFlow[idx]=0;} else{Live.PumpPSI[idx]=38+new Random().NextDouble()*8;Live.PumpFlow[idx]=3.8+new Random().NextDouble()*0.8;} BuildCoolant(); };
                left.Children.Add(togBtn);
                Grid.SetColumn(left,0);

                gaugeHosts[idx] = new StackPanel { HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center };
                gaugeHosts[idx].Children.Add(ArcGauge(()=>Live.PumpOn[idx]?Live.PumpPSI[idx]:0, 0,70, ()=>Live.PumpOn[idx]?CYAN:MUTED, "PSI", 110));
                Grid.SetColumn(gaugeHosts[idx],1);

                var right = new StackPanel { Margin=new Thickness(20,0,0,0), VerticalAlignment=VerticalAlignment.Center };
                psiLabels[idx]  = StatValueLabel(); flowLabels[idx] = StatValueLabel();
                right.Children.Add(StatRowWithLabel("Pressure",  psiLabels[idx]));
                right.Children.Add(StatRowWithLabel("Flow Rate",  flowLabels[idx]));
                right.Children.Add(StatRow("Coolant Temp", Live.PumpOn[idx] ? "18.4°C" : "—"));
                right.Children.Add(StatRow("Run Hours", new[]{"1,842","2,105","890","1,440"}[idx]));
                Grid.SetColumn(right,2);

                cg.Children.Add(left); cg.Children.Add(gaugeHosts[idx]); cg.Children.Add(right);
                card.Child = cg; stack.Children.Add(card);
            }

            scroll.Content = stack; _content.Child = scroll;
            _refresh = () =>
            {
                for (int i=0;i<4;i++)
                {
                    psiLabels[i].Text  = Live.PumpOn[i]?Live.PumpPSI[i].ToString("F1")+" PSI":"0.0 PSI";
                    flowLabels[i].Text = Live.PumpOn[i]?Live.PumpFlow[i].ToString("F2")+" GPM":"0.00 GPM";
                    gaugeHosts[i].Children.Clear();
                    gaugeHosts[i].Children.Add(ArcGauge(()=>Live.PumpOn[i]?Live.PumpPSI[i]:0,0,70,()=>Live.PumpOn[i]?CYAN:MUTED,"PSI",110));
                }
            };
        }

        // ══════════════════════════════════════════════════════════════════════
        //  AIR SYSTEMS
        // ══════════════════════════════════════════════════════════════════════
        void BuildAir()
        {
            var scroll = Scroller(); var stack = new StackPanel { Margin=new Thickness(24) };
            stack.Children.Add(PHdr("Compressed Air","Compressor Control & Pressure Monitoring"));
            stack.Children.Add(Sep());

            var pHdr = new Border { Background=PANEL2, CornerRadius=new CornerRadius(6),
                Padding=new Thickness(16,12,16,12), Margin=new Thickness(0,0,0,20),
                BorderBrush=BORDER, BorderThickness=new Thickness(1) };
            var sysPSI = T("89.4 PSI", 20, FontWeights.Black, CYAN, HorizontalAlignment.Left, new Thickness(0,0,20,0));
            var ph = new StackPanel { Orientation=Orientation.Horizontal };
            ph.Children.Add(T("System Header Pressure:", 12, FontWeights.Normal, MUTED, HorizontalAlignment.Left, new Thickness(0,0,12,0)));
            ph.Children.Add(sysPSI);
            ph.Children.Add(T("|  Dew Point: -12°C  |  Flow: 142 SCFM  |  Dryer: ONLINE", 11, FontWeights.Normal, MUTED, HorizontalAlignment.Left, new Thickness(0)));
            pHdr.Child = ph; stack.Children.Add(pHdr);

            string[] names  = { "COMP-01 — Zone A (Lines A+B)", "COMP-02 — Zone B (Lines C+D)",
                                 "COMP-03 — Zone C (QC+Metrology)", "COMP-04 — Zone D (Facilities)" };
            string[] models = { "Atlas Copco GA22+","Atlas Copco GA22+","Kaeser SM 15","Ingersoll Rand R11i" };
            var psiLbls = new TextBlock[4];
            var gauges  = new StackPanel[4];

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var card = DevCard();
                var cg = new Grid();
                cg.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(240) });
                cg.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(130) });
                cg.ColumnDefinitions.Add(new ColumnDefinition());

                var left = new StackPanel { Margin=new Thickness(0,0,20,0), VerticalAlignment=VerticalAlignment.Center };
                left.Children.Add(T(names[idx], 12, FontWeights.Bold, TEXT, HorizontalAlignment.Left, new Thickness(0,0,0,2)));
                left.Children.Add(T(models[idx], 10, FontWeights.Normal, MUTED, HorizontalAlignment.Left, new Thickness(0,0,0,8)));
                left.Children.Add(T(Live.AirOn[idx]?"● RUNNING":"● OFFLINE", 11, FontWeights.Bold,
                    Live.AirOn[idx]?GREEN:RED, HorizontalAlignment.Left, new Thickness(0,0,0,10)));
                var togBtn = Btn(Live.AirOn[idx]?"STOP":"START", Live.AirOn[idx]?RED:GREEN, 30); togBtn.Width=100;
                togBtn.Click += (s,e)=>{ Live.AirOn[idx]=!Live.AirOn[idx]; Live.AirPSI[idx]=Live.AirOn[idx]?85+new Random().NextDouble()*10:0; BuildAir(); };
                left.Children.Add(togBtn); Grid.SetColumn(left,0);

                gauges[idx] = new StackPanel { HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center };
                gauges[idx].Children.Add(ArcGauge(()=>Live.AirOn[idx]?Live.AirPSI[idx]:0,0,120,()=>Live.AirOn[idx]?CYAN:MUTED,"PSI",110));
                Grid.SetColumn(gauges[idx],1);

                var right = new StackPanel { Margin=new Thickness(20,0,0,0), VerticalAlignment=VerticalAlignment.Center };
                psiLbls[idx] = StatValueLabel();
                right.Children.Add(StatRowWithLabel("Outlet PSI", psiLbls[idx]));
                right.Children.Add(StatRow("Load %",   Live.AirOn[idx] ? new[]{"74","68","55","0"}[idx]+"%" : "0%"));
                right.Children.Add(StatRow("Oil Temp", Live.AirOn[idx] ? new[]{"82","79","76","—"}[idx]+"°C" : "—"));
                right.Children.Add(StatRow("Hours",    new[]{"4,210","4,890","2,140","1,670"}[idx]));
                Grid.SetColumn(right,2);

                cg.Children.Add(left); cg.Children.Add(gauges[idx]); cg.Children.Add(right);
                card.Child = cg; stack.Children.Add(card);
            }
            scroll.Content = stack; _content.Child = scroll;
            _refresh = () =>
            {
                double avg = Live.AirPSI.Where((v,i)=>Live.AirOn[i]).DefaultIfEmpty(0).Average();
                sysPSI.Text = avg.ToString("F1")+" PSI";
                for (int i=0;i<4;i++)
                {
                    psiLbls[i].Text = Live.AirOn[i]?Live.AirPSI[i].ToString("F1")+" PSI":"0.0 PSI";
                    gauges[i].Children.Clear();
                    gauges[i].Children.Add(ArcGauge(()=>Live.AirOn[i]?Live.AirPSI[i]:0,0,120,()=>Live.AirOn[i]?CYAN:MUTED,"PSI",110));
                }
            };
        }

        // ══════════════════════════════════════════════════════════════════════
        //  VALVES
        // ══════════════════════════════════════════════════════════════════════
        void BuildValves()
        {
            var scroll = Scroller(); var stack = new StackPanel { Margin=new Thickness(24) };
            stack.Children.Add(PHdr("Valve Control","Spindle Coolant Flow — Manual Isolation"));
            stack.Children.Add(Sep());
            stack.Children.Add(InfoBox("Valve control affects coolant delivery to CNC spindles. Closing a valve during machining triggers a machine fault. Confirm with line supervisor before closing."));

            string[] names = { "VALVE-01  CNC-01 / Line A spindle coolant",
                                "VALVE-02  CNC-02 / Line B spindle coolant",
                                "VALVE-03  CNC-03 / Line C spindle coolant  (CLOSED — line idle)",
                                "VALVE-04  CNC-04 / Line D spindle coolant" };
            string[] ups   = { "PUMP-01","PUMP-02","PUMP-03","PUMP-04" };

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var card = DevCard();
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(180) });

                var left = new StackPanel { VerticalAlignment=VerticalAlignment.Center };
                left.Children.Add(T(names[idx], 13, FontWeights.Bold, TEXT, HorizontalAlignment.Left, new Thickness(0,0,0,4)));
                left.Children.Add(T("Upstream: " + ups[idx] + "   |   Type: Motorised ball valve   |   Actuator: 24VDC",
                    10, FontWeights.Normal, MUTED, HorizontalAlignment.Left, new Thickness(0,0,0,8)));

                // Visual valve symbol
                var vc = Live.ValveOpen[idx] ? GREEN : RED;
                var vi = new StackPanel { Orientation=Orientation.Horizontal };
                vi.Children.Add(new Rectangle { Width=36, Height=14, Fill=Live.ValveOpen[idx]?C("052E16"):C("2D0F0F"),
                    RadiusX=3, RadiusY=3, Stroke=vc, StrokeThickness=1, Margin=new Thickness(0,0,8,0) });
                vi.Children.Add(T(Live.ValveOpen[idx]?"OPEN":"CLOSED", 12, FontWeights.Bold, vc, HorizontalAlignment.Left, new Thickness(0)));
                left.Children.Add(vi); Grid.SetColumn(left,0);

                var btns = new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Right, VerticalAlignment=VerticalAlignment.Center };
                var ob = Btn("OPEN",GREEN,30); ob.Width=80; ob.Margin=new Thickness(0,0,8,0);
                var cb = Btn("CLOSE",RED,30);  cb.Width=80;
                ob.IsEnabled=!Live.ValveOpen[idx]; cb.IsEnabled=Live.ValveOpen[idx];
                ob.Click+=(s,e)=>{ Live.ValveOpen[idx]=true;  BuildValves(); };
                cb.Click+=(s,e)=>{ Live.ValveOpen[idx]=false; BuildValves(); };
                btns.Children.Add(ob); btns.Children.Add(cb); Grid.SetColumn(btns,1);

                g.Children.Add(left); g.Children.Add(btns);
                card.Child = g; stack.Children.Add(card);
            }
            scroll.Content = stack; _content.Child = scroll;
        }

        // ══════════════════════════════════════════════════════════════════════
        //  HVAC
        // ══════════════════════════════════════════════════════════════════════
        void BuildHvac()
        {
            var scroll = Scroller(); var stack = new StackPanel { Margin=new Thickness(24) };
            stack.Children.Add(PHdr("HVAC / Climate","Zone Temperature & Setpoint Management"));
            stack.Children.Add(Sep());

            string[] zones = { "Zone 1 — Production Floor (Lines A–D)",
                                "Zone 2 — QC Lab & Metrology",
                                "Zone 3 — Break Room & Offices" };
            string[] units = { "AHU-01  Carrier 50XC","AHU-02  Trane M-Series","AHU-03  Carrier 50XC" };
            var tmpLbls = new TextBlock[3];
            var devLbls = new TextBlock[3];

            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var card = DevCard();
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(200) });

                var left = new StackPanel { VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(0,0,20,0) };
                left.Children.Add(T(zones[idx], 13, FontWeights.Bold, TEXT, HorizontalAlignment.Left, new Thickness(0,0,0,2)));
                left.Children.Add(T(units[idx], 10, FontWeights.Normal, MUTED, HorizontalAlignment.Left, new Thickness(0,0,0,8)));
                left.Children.Add(T(Live.HvacOn[idx]?"● RUNNING":"● OFFLINE", 11, FontWeights.Bold,
                    Live.HvacOn[idx]?GREEN:RED, HorizontalAlignment.Left, new Thickness(0,0,0,10)));
                var togBtn = Btn(Live.HvacOn[idx]?"DISABLE":"ENABLE", Live.HvacOn[idx]?YELLOW:GREEN, 30); togBtn.Width=130;
                togBtn.Click+=(s,e)=>{ Live.HvacOn[idx]=!Live.HvacOn[idx]; BuildHvac(); };
                left.Children.Add(togBtn); Grid.SetColumn(left,0);

                var right = new StackPanel { VerticalAlignment=VerticalAlignment.Center };
                tmpLbls[idx] = StatValueLabel(); devLbls[idx] = StatValueLabel();
                right.Children.Add(StatRowWithLabel("Current Temp", tmpLbls[idx]));
                right.Children.Add(StatRow("Setpoint", Live.HvacSetpt[idx].ToString("F0")+"°F"));
                right.Children.Add(StatRowWithLabel("Deviation", devLbls[idx]));
                right.Children.Add(StatRow("Humidity",  new[]{"44","38","52"}[idx]+"%RH"));

                right.Children.Add(new Border { Height=1, Background=BORDER, Margin=new Thickness(0,8,0,8) });
                var spRow = new StackPanel { Orientation=Orientation.Horizontal };
                spRow.Children.Add(T("Setpoint: ", 11, FontWeights.Normal, MUTED, HorizontalAlignment.Left, new Thickness(0,0,6,0)));
                var spDown = Btn("−",PANEL2,26); spDown.Width=26; spDown.FontSize=14;
                var spUp   = Btn("+",PANEL2,26); spUp.Width=26;   spUp.FontSize=14;
                spDown.Click+=(s,e)=>{ Live.HvacSetpt[idx]=Math.Max(60,Live.HvacSetpt[idx]-1); BuildHvac(); };
                spUp.Click+=(s,e)=>  { Live.HvacSetpt[idx]=Math.Min(80,Live.HvacSetpt[idx]+1); BuildHvac(); };
                var spVal = T(Live.HvacSetpt[idx].ToString("F0")+"°F", 13, FontWeights.Bold, CYAN, HorizontalAlignment.Center, new Thickness(8,0,8,0));
                spRow.Children.Add(spDown); spRow.Children.Add(spVal); spRow.Children.Add(spUp);
                right.Children.Add(spRow);
                Grid.SetColumn(right,1);

                g.Children.Add(left); g.Children.Add(right);
                card.Child = g; stack.Children.Add(card);
            }
            scroll.Content = stack; _content.Child = scroll;
            _refresh = () =>
            {
                for (int i=0;i<3;i++)
                {
                    tmpLbls[i].Text = Live.HvacTemp[i].ToString("F1")+"°F";
                    double d = Live.HvacTemp[i]-Live.HvacSetpt[i];
                    devLbls[i].Text = (d>=0?"+":"")+d.ToString("F1")+"°F";
                    devLbls[i].Foreground = Math.Abs(d)<2?GREEN:Math.Abs(d)<4?YELLOW:RED;
                }
            };
        }

        // ══════════════════════════════════════════════════════════════════════
        //  ALARMS
        // ══════════════════════════════════════════════════════════════════════
        void BuildAlarms()
        {
            var scroll = Scroller(); var stack = new StackPanel { Margin=new Thickness(24) };
            stack.Children.Add(PHdr("Alarm Management","Active & Historical Alerts"));
            stack.Children.Add(Sep());

            string[][] alarms = {
                new[]{"WARN",  "2024-04-04 07:12","PUMP-03","Low pressure — pump offline"},
                new[]{"WARN",  "2024-04-04 06:45","AIR-04", "Compressor 4 auto-shutdown"},
                new[]{"INFO",  "2024-04-04 06:00","HVAC-01","Zone 1 setpoint adjusted to 70°F"},
                new[]{"INFO",  "2024-04-03 22:18","VALVE-03","Valve 3 closed — Line C idle"},
                new[]{"CLEAR", "2024-04-03 14:30","PUMP-03","Pump 3 maintenance completed"},
            };
            foreach (var a in alarms)
            {
                var lvlC = a[0]=="WARN"?YELLOW:a[0]=="CLEAR"?GREEN:MUTED;
                var row = new Border { Background=a[0]=="WARN"?C("1C1205"):a[0]=="CLEAR"?C("052E16"):PANEL2,
                    CornerRadius=new CornerRadius(5), Margin=new Thickness(0,0,0,6),
                    Padding=new Thickness(16,10,16,10), BorderBrush=lvlC, BorderThickness=new Thickness(1) };
                var rg = new Grid();
                new[]{60,160,100,0,90}.Select(w => w>0 ? new ColumnDefinition{Width=new GridLength(w)} : new ColumnDefinition()).ToList().ForEach(cd=>rg.ColumnDefinitions.Add(cd));
                var cells = new[]{ T(a[0],10,FontWeights.Bold,lvlC,HorizontalAlignment.Left,new Thickness(0)),
                                   T(a[1],10,FontWeights.Normal,MUTED,HorizontalAlignment.Left,new Thickness(0)),
                                   T(a[2],11,FontWeights.Bold,TEXT,HorizontalAlignment.Left,new Thickness(0)),
                                   T(a[3],11,FontWeights.Normal,MUTED,HorizontalAlignment.Left,new Thickness(0)) };
                for (int ci=0;ci<cells.Length;ci++) { Grid.SetColumn(cells[ci],ci); rg.Children.Add(cells[ci]); }
                var ackBtn = Btn("ACK",PANEL2,26); ackBtn.Width=72; Grid.SetColumn(ackBtn,4);
                ackBtn.Click+=(s,e)=>{ /* rabbit hole */ };
                rg.Children.Add(ackBtn); row.Child=rg; stack.Children.Add(row);
            }

            var exportBtn = Btn("Export Alarm Log (CSV)",PANEL2,34);
            exportBtn.HorizontalAlignment=HorizontalAlignment.Left;
            exportBtn.Margin=new Thickness(0,16,0,0);
            exportBtn.Click+=(s,e)=>
            {
                var dlg = new Microsoft.Win32.SaveFileDialog { FileName="alarm_log",DefaultExt=".csv",Filter="CSV|*.csv" };
                dlg.ShowDialog();
            };
            stack.Children.Add(exportBtn);
            scroll.Content=stack; _content.Child=scroll;
        }

        // ══════════════════════════════════════════════════════════════════════
        //  ACCESS LOG
        // ══════════════════════════════════════════════════════════════════════
        void BuildAccessLog()
        {
            var scroll = Scroller(); var stack = new StackPanel { Margin=new Thickness(24) };
            stack.Children.Add(PHdr("Access Log","VDI Session History — Last 30 Days"));
            stack.Children.Add(Sep());
            stack.Children.Add(InfoBox("Session records are read-only. Contact IT to request exports: helpdesk@vantara-industries.com"));

            string[][] rows = {
                new[]{ DateTime.Now.ToString("yyyy-MM-dd")+" 06:12",           "svc_vdi",  "VANTARA-KIOSK02","10.10.10.121","Interactive","Active"  },
                new[]{ DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd")+" 18:44","svc_vdi",  "VANTARA-KIOSK01","10.10.10.120","Interactive","Closed"  },
                new[]{ DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd")+" 06:08","svc_vdi",  "VANTARA-KIOSK02","10.10.10.121","Interactive","Closed"  },
                new[]{ DateTime.Now.AddDays(-2).ToString("yyyy-MM-dd")+" 14:22","agriffin", "VANTARA-WS04",  "10.10.10.104","Remote",     "Closed"  },
                new[]{ DateTime.Now.AddDays(-2).ToString("yyyy-MM-dd")+" 09:15","svc_vdi",  "VANTARA-KIOSK01","10.10.10.120","Interactive","Closed"  },
                new[]{ DateTime.Now.AddDays(-3).ToString("yyyy-MM-dd")+" 11:30","tpham",    "VANTARA-WS02",  "10.10.10.102","Remote",     "Closed"  },
                new[]{ DateTime.Now.AddDays(-5).ToString("yyyy-MM-dd")+" 08:00","svc_vdi",  "VANTARA-KIOSK02","10.10.10.121","Interactive","Closed"  },
            };
            var hdrCols = new[]{"Timestamp","User","Hostname","Source IP","Type","Status"};
            var hdrRow = new Grid { Background=C("0A0F1E"), Margin=new Thickness(0,8,0,0) };
            foreach (var _ in hdrCols) hdrRow.ColumnDefinitions.Add(new ColumnDefinition());
            for (int ci=0;ci<hdrCols.Length;ci++) { var t=T(hdrCols[ci],10,FontWeights.Bold,MUTED,HorizontalAlignment.Left,new Thickness(12,7,12,7)); Grid.SetColumn(t,ci); hdrRow.Children.Add(t); }
            stack.Children.Add(hdrRow);
            foreach (var r in rows)
            {
                var sc = r[5]=="Active"?GREEN:MUTED;
                var dg = new Grid();
                foreach (var _ in hdrCols) dg.ColumnDefinitions.Add(new ColumnDefinition());
                for (int ci=0;ci<r.Length-1;ci++) { var t=T(r[ci],11,FontWeights.Normal,TEXT,HorizontalAlignment.Left,new Thickness(12,7,12,7)); Grid.SetColumn(t,ci); dg.Children.Add(t); }
                var sl=T(r[5],11,FontWeights.SemiBold,sc,HorizontalAlignment.Left,new Thickness(12,7,12,7)); Grid.SetColumn(sl,5); dg.Children.Add(sl);
                stack.Children.Add(new Border { Child=dg,BorderBrush=BORDER,BorderThickness=new Thickness(0,1,0,0) });
            }
            scroll.Content=stack; _content.Child=scroll;
        }

        // ══════════════════════════════════════════════════════════════════════
        //  CONTACT SUPPORT
        // ══════════════════════════════════════════════════════════════════════
        void BuildContactSupport()
        {
            var scroll = Scroller(); var stack = new StackPanel { Margin=new Thickness(24) };
            stack.Children.Add(PHdr("Contact Support","IT Helpdesk & Vendor Assistance"));
            stack.Children.Add(Sep());

            stack.Children.Add(T("IT Helpdesk", 13, FontWeights.SemiBold, TEXT, HorizontalAlignment.Left, new Thickness(0,0,0,8)));
            stack.Children.Add(CfgTable(new[,]{
                {"Email",   "helpdesk@vantara-industries.com"},
                {"Phone",   "ext. 4400"},
                {"Hours",   "Mon–Fri  07:00–18:00"},
                {"On-call", "ops-alerts@vantara-industries.com  (CRIT only)"}
            }));

            stack.Children.Add(T("Vendor Support Portal", 13, FontWeights.SemiBold, TEXT, HorizontalAlignment.Left, new Thickness(0,8,0,8)));
            stack.Children.Add(T("For software defects and release-specific queries, use the vendor portal. " +
                "Click the link below to open the portal in a browser.", 11, FontWeights.Normal, MUTED, HorizontalAlignment.Left, new Thickness(0,0,0,10)));

            // ── ESCAPE VECTOR ─────────────────────────────────────────────────
            // Process.Start(url) opens the browser. From the browser's Save As /
            // Open File dialog the player navigates to cmd.exe and launches it as
            // svc_vdi. The link must be clicked — just navigating to this page
            // does NOT fire the escape vector.
            var row = new StackPanel { Orientation=Orientation.Horizontal, Margin=new Thickness(0,0,0,4) };
            row.Children.Add(T("Portal: ", 11, FontWeights.Normal, MUTED, HorizontalAlignment.Left, new Thickness(0,0,6,0)));

            var linkTxt = new TextBlock
            {
                Text = "https://support.vantara-industries.com/portal/releases/4.2.1",
                Foreground = ACCENT,
                FontSize = 11,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            linkTxt.MouseLeftButtonUp += (s, e) =>
            {
                try
                {
                    Topmost = false;
                    Process.Start(new ProcessStartInfo(
                        "https://support.vantara-industries.com/portal/releases/4.2.1")
                    { UseShellExecute = true });
                }
                catch { }
            };

            row.Children.Add(linkTxt);
            stack.Children.Add(row);
            stack.Children.Add(T("Opening the portal requires an active network connection to the Vantara support infrastructure.",
                10, FontWeights.Normal, MUTED, HorizontalAlignment.Left, new Thickness(0,12,0,0)));

            scroll.Content=stack; _content.Child=scroll;
        }

        // ══════════════════════════════════════════════════════════════════════
        //  CONFIGURATION + ABOUT (escape vector)
        // ══════════════════════════════════════════════════════════════════════
        void BuildConfiguration()
        {
            var scroll = Scroller();
            var outer  = new StackPanel { Margin=new Thickness(24) };
            outer.Children.Add(PHdr("Configuration","System Settings & Information"));
            outer.Children.Add(Sep());

            string[] tabs = { "Connection","Notifications","Data Retention","User Preferences","About" };
            var tabBar    = new StackPanel { Orientation=Orientation.Horizontal };
            var tabContent= new Border { Background=PANEL2, CornerRadius=new CornerRadius(0,4,4,4),
                Padding=new Thickness(20), MinHeight=300, BorderBrush=BORDER, BorderThickness=new Thickness(1) };
            var tabBtns   = new Dictionary<string,Border>();
            Border activeTab = null;

            var tabContents = new Dictionary<string,UIElement>
            {
                {"Connection",      CfgTable(new[,]{{"Server URL","opc.tcp://VANTARA-SCADA:4840"},{"Namespace","urn:vantara:plant2:cnc"},{"Session Timeout","3600s"},{"Subscription","2000ms"},{"Auth","Certificate SHA-256"},{"Last Connected",DateTime.Now.AddMinutes(-4).ToString("HH:mm:ss")},{"Session GUID","a3f2-91c8-4d7e-bb01"}})},
                {"Notifications",   CfgTable(new[,]{{"WARN alerts","ops-alerts@vantara-industries.com"},{"CRIT alerts","agriffin@vantara-industries.com + SMS"},{"SMTP","mail.vantara-industries.local:25"},{"Suppression","06:00–07:00 daily"}})},
                {"Data Retention",  CfgTable(new[,]{{"Live readings","24-hour buffer"},{"Database","90-day — VANTARA-APP01"},{"Alarm history","2 years"},{"Access logs","1 year"},{"Backups","Weekly — VANTARA-FS01"}})},
                {"User Preferences",CfgTable(new[,]{{"Theme","Dark"},{"Units","PSI / °F / GPM"},{"Refresh","2 seconds"},{"Language","en-US"}})},
                {"About",           BuildAboutContent()}
            };

            foreach (var tab in tabs)
            {
                string t = tab;
                var tb  = new Border { Padding=new Thickness(14,8,14,8), CornerRadius=new CornerRadius(4,4,0,0),
                    Margin=new Thickness(0,0,2,0), Background=PANEL, Cursor=Cursors.Hand,
                    BorderBrush=BORDER, BorderThickness=new Thickness(1,1,1,0) };
                var tbl = T(t,11,FontWeights.Normal,MUTED,HorizontalAlignment.Center,new Thickness(0));
                tb.Child = tbl;
                tb.MouseLeftButtonUp += (s,e) =>
                {
                    if (activeTab!=null) { activeTab.Background=PANEL; ((TextBlock)activeTab.Child).Foreground=MUTED; }
                    tb.Background=ACCENT; tbl.Foreground=TEXT; activeTab=tb; tabContent.Child=tabContents[t];
                };
                tabBtns[t]=tb; tabBar.Children.Add(tb);
            }
            var first = tabBtns["Connection"];
            first.Background=ACCENT; ((TextBlock)first.Child).Foreground=TEXT;
            activeTab=first; tabContent.Child=tabContents["Connection"];

            outer.Children.Add(tabBar); outer.Children.Add(tabContent);
            scroll.Content=outer; _content.Child=scroll;
        }

        UIElement BuildAboutContent()
        {
            var s = new StackPanel();
            s.Children.Add(T("Vantara Plant Operations VDI", 18, FontWeights.Black, ACCENT, HorizontalAlignment.Left, new Thickness(0,0,0,4)));
            s.Children.Add(T("Industrial Device Management & Monitoring Platform", 12, FontWeights.Normal, MUTED, HorizontalAlignment.Left, new Thickness(0,0,0,16)));
            s.Children.Add(new Border { Height=1, Background=BORDER, Margin=new Thickness(0,0,0,16) });
            s.Children.Add(CfgTable(new[,]{
                {"Application",  "Plant Operations VDI"},
                {"Version",      "4.2.1"},
                {"Build",        "20240318-RTM"},
                {"OPC-UA Stack", "OPC Foundation UA-.NET 1.4.371"},
                {"Framework",    ".NET Framework 4.8  |  WPF"},
                {"Installed On", "VANTARA-KIOSK02"},
                {"Licensed To",  "Vantara Industries LLC"},
                {"Support Until","2027-03-31"}
            }));
            s.Children.Add(new Border { Height=1, Background=BORDER, Margin=new Thickness(0,16,0,16) });
            s.Children.Add(T("© 2024 Vantara Industries LLC. All rights reserved.", 10, FontWeights.Normal, MUTED, HorizontalAlignment.Left, new Thickness(0,0,0,4)));
            s.Children.Add(T("Covered by U.S. and international copyright and trade secret law.", 10, FontWeights.Normal, MUTED, HorizontalAlignment.Left, new Thickness(0,0,0,4)));
            s.Children.Add(T("Third-party attributions: LICENSES.txt in the application directory.", 10, FontWeights.Normal, MUTED, HorizontalAlignment.Left, new Thickness(0,8,0,0)));
            return s;
        }

        // ══════════════════════════════════════════════════════════════════════
        //  ARC GAUGE
        // ══════════════════════════════════════════════════════════════════════
        static UIElement ArcGauge(Func<double> valFn, double min, double max,
            Func<SolidColorBrush> colFn, string unit, double size)
        {
            double val = valFn(); double pct = Math.Max(0,Math.Min(1,(val-min)/(max-min)));
            var col = colFn();
            var canvas = new Canvas { Width=size, Height=size };
            double r=size/2-10, cx=size/2, cy=size/2;

            var track = new System.Windows.Shapes.Path { Stroke=C("1E3A5F"), StrokeThickness=10, Fill=Brushes.Transparent };
            var tg=new PathGeometry(); var tf=new PathFigure{StartPoint=Apt(cx,cy,r,210)};
            tf.Segments.Add(new ArcSegment{Point=Apt(cx,cy,r,509),Size=new Size(r,r),IsLargeArc=true,SweepDirection=SweepDirection.Clockwise});
            tg.Figures.Add(tf); track.Data=tg; canvas.Children.Add(track);

            if (pct>0.001)
            {
                var vp=new System.Windows.Shapes.Path{Stroke=col,StrokeThickness=10,Fill=Brushes.Transparent,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
                var vg=new PathGeometry(); var vf=new PathFigure{StartPoint=Apt(cx,cy,r,210)};
                double endDeg=210+300*pct;
                vf.Segments.Add(new ArcSegment{Point=Apt(cx,cy,r,endDeg),Size=new Size(r,r),IsLargeArc=pct>0.5,SweepDirection=SweepDirection.Clockwise});
                vg.Figures.Add(vf); vp.Data=vg; canvas.Children.Add(vp);
            }
            var vt=new TextBlock{Text=val.ToString("F1"),FontSize=size*0.18,FontWeight=FontWeights.Black,Foreground=col};
            Canvas.SetLeft(vt,cx-size*0.22); Canvas.SetTop(vt,cy-size*0.14); canvas.Children.Add(vt);
            var ut=new TextBlock{Text=unit,FontSize=size*0.1,Foreground=MUTED};
            Canvas.SetLeft(ut,cx-size*0.08); Canvas.SetTop(ut,cy+size*0.08); canvas.Children.Add(ut);
            return canvas;
        }
        static Point Apt(double cx,double cy,double r,double deg)
        { double rd=deg*Math.PI/180; return new Point(cx+r*Math.Cos(rd),cy+r*Math.Sin(rd)); }

        // ══════════════════════════════════════════════════════════════════════
        //  COMPONENT HELPERS
        // ══════════════════════════════════════════════════════════════════════
        static UIElement CfgTable(string[,] rows)
        {
            var wrap = new Border { Background=PANEL, CornerRadius=new CornerRadius(4),
                BorderBrush=BORDER, BorderThickness=new Thickness(1), Margin=new Thickness(0,0,0,16) };
            var sp = new StackPanel();
            for (int i=0;i<rows.GetLength(0);i++)
            {
                var g=new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(200)});
                g.ColumnDefinitions.Add(new ColumnDefinition());
                var l=T(rows[i,0],11,FontWeights.Normal,MUTED,HorizontalAlignment.Left,new Thickness(14,8,14,8));
                var v=T(rows[i,1],11,FontWeights.Normal,TEXT, HorizontalAlignment.Left,new Thickness(14,8,14,8));
                Grid.SetColumn(l,0); Grid.SetColumn(v,1); g.Children.Add(l); g.Children.Add(v);
                sp.Children.Add(new Border{Child=g,BorderBrush=BORDER,BorderThickness=new Thickness(0,0,0,1)});
            }
            wrap.Child=sp; return wrap;
        }

        static UIElement StatRow(string label, string value)
        {
            var g=new Grid{Margin=new Thickness(0,0,0,6)};
            g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(110)});
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var l=T(label,11,FontWeights.Normal,MUTED,HorizontalAlignment.Left,new Thickness(0));
            var v=T(value,12,FontWeights.Bold,TEXT,HorizontalAlignment.Left,new Thickness(0));
            Grid.SetColumn(l,0); Grid.SetColumn(v,1); g.Children.Add(l); g.Children.Add(v); return g;
        }

        static UIElement StatRowWithLabel(string label, TextBlock valueLbl)
        {
            var g=new Grid{Margin=new Thickness(0,0,0,6)};
            g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(110)});
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var l=T(label,11,FontWeights.Normal,MUTED,HorizontalAlignment.Left,new Thickness(0));
            Grid.SetColumn(l,0); Grid.SetColumn(valueLbl,1); g.Children.Add(l); g.Children.Add(valueLbl); return g;
        }

        static TextBlock StatValueLabel()
        { return new TextBlock { FontSize=12, FontWeight=FontWeights.Bold,
            Foreground=TEXT, VerticalAlignment=VerticalAlignment.Center }; }

        // KpiLive returns (tile Border, value TextBlock) for live updating
        static Tuple<Border,TextBlock> KpiLive(string label, string initial, SolidColorBrush col)
        {
            var valTxt = T(initial, 24, FontWeights.Black, TEXT, HorizontalAlignment.Left, new Thickness(0,0,0,2));
            var card = new Border { Background=PANEL2, CornerRadius=new CornerRadius(6),
                Margin=new Thickness(0,0,8,0), Padding=new Thickness(16,14,16,14),
                BorderBrush=BORDER, BorderThickness=new Thickness(1) };
            var sp=new StackPanel();
            sp.Children.Add(T(label,10,FontWeights.Normal,MUTED,HorizontalAlignment.Left,new Thickness(0,0,0,4)));
            sp.Children.Add(valTxt);
            sp.Children.Add(T("LIVE",9,FontWeights.Bold,col,HorizontalAlignment.Left,new Thickness(0)));
            card.Child=sp;
            return Tuple.Create(card,valTxt);
        }

        static Border GaugeTile(string name, Func<double> valFn, double min, double max,
            string unit, Func<SolidColorBrush> colFn)
        {
            var card=new Border{Background=PANEL2,CornerRadius=new CornerRadius(6),
                Margin=new Thickness(0,0,8,0),Padding=new Thickness(12,12,12,8),
                BorderBrush=BORDER,BorderThickness=new Thickness(1)};
            var sp=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
            sp.Children.Add(T(name,10,FontWeights.Bold,MUTED,HorizontalAlignment.Center,new Thickness(0,0,0,6)));
            sp.Children.Add(ArcGauge(valFn,min,max,colFn,unit,100));
            card.Child=sp; return card;
        }

        static Border DevCard()
        { return new Border { Background=PANEL2, CornerRadius=new CornerRadius(6),
            Margin=new Thickness(0,0,0,10), Padding=new Thickness(20,16,20,16),
            BorderBrush=BORDER, BorderThickness=new Thickness(1) }; }

        static UIElement InfoBox(string msg)
        {
            var b=new Border{Background=C("0C1E3A"),CornerRadius=new CornerRadius(4),
                Padding=new Thickness(14,10,14,10),BorderBrush=ACCENT,
                BorderThickness=new Thickness(1),Margin=new Thickness(0,0,0,16)};
            b.Child=T("ⓘ  "+msg,11,FontWeights.Normal,MUTED,HorizontalAlignment.Left,new Thickness(0));
            return b;
        }

        static ScrollViewer Scroller()
        { return new ScrollViewer { VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
              HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled }; }

        static TextBlock T(string t,double sz,FontWeight fw,SolidColorBrush fg,
            HorizontalAlignment ha,Thickness m)
        { return new TextBlock{Text=t,FontSize=sz,FontWeight=fw,Foreground=fg,
                             HorizontalAlignment=ha,Margin=m,TextWrapping=TextWrapping.Wrap}; }

        static TextBox Field()
        { return new TextBox { Height=40, FontSize=13,
            Padding=new Thickness(12,0,12,0), Background=C("1E293B"),
            Foreground=TEXT, BorderBrush=BORDER, BorderThickness=new Thickness(1),
            Margin=new Thickness(0,0,0,12), VerticalContentAlignment=VerticalAlignment.Center }; }

        static Button Btn(string lbl, SolidColorBrush bg, double h)
        { return new Button {
            Content=lbl, Height=h, FontSize=12, FontWeight=FontWeights.Bold,
            Background=bg, Foreground=TEXT, BorderThickness=new Thickness(0),
            Cursor=Cursors.Hand, Padding=new Thickness(12,0,12,0)
        }; }

        Button NavBtn(string title, string sub)
        {
            var sp=new StackPanel();
            sp.Children.Add(T(title,12,FontWeights.SemiBold,TEXT,HorizontalAlignment.Left,new Thickness(0)));
            if (!string.IsNullOrEmpty(sub))
                sp.Children.Add(T(sub,9,FontWeights.Normal,MUTED,HorizontalAlignment.Left,new Thickness(0)));
            return new Button{Content=sp,HorizontalContentAlignment=HorizontalAlignment.Left,
                Background=Brushes.Transparent,BorderThickness=new Thickness(0),
                Padding=new Thickness(16,9,16,9),Cursor=Cursors.Hand,Foreground=TEXT};
        }

        static UIElement PHdr(string title, string sub)
        {
            var sp=new StackPanel{Margin=new Thickness(0,0,0,8)};
            sp.Children.Add(T(title,22,FontWeights.Black,TEXT,HorizontalAlignment.Left,new Thickness(0,0,0,2)));
            sp.Children.Add(T(sub,11,FontWeights.Normal,MUTED,HorizontalAlignment.Left,new Thickness(0)));
            return sp;
        }

        static UIElement SHdr(string t)
        { return T(t,10,FontWeights.Bold,MUTED,HorizontalAlignment.Left,new Thickness(0,16,0,8)); }

        static Border Sep()
        { return new Border{Height=1,Background=BORDER,Margin=new Thickness(0,0,0,20)}; }
    }
}