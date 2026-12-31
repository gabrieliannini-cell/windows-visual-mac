using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

// Barra superior. So WPF por codigo, C# 5.
static class Barra
{
    static readonly Color Verde = Color.FromRgb(0x30, 0xD1, 0x58), Amarelo = Color.FromRgb(0xFF, 0xD6, 0x0A);
    static readonly Color Laranja = Color.FromRgb(0xFF, 0x9F, 0x0A), Vermelho = Color.FromRgb(0xFF, 0x45, 0x3A);
    static FontFamily Fonte { get { return Mac.Fonte; } }
    static readonly FontFamily FonteIcone = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
    internal static readonly bool Pt = CultureInfo.CurrentUICulture.Name.StartsWith("pt", StringComparison.Ordinal);
    static readonly Dictionary<string, string> nomes = new Dictionary<string, string>();

    // Volume: IAudioEndpointVolume. Os metodos nao usados so ocupam a posicao certa da vtable.
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] internal class MMDeviceEnumerator { } // um so no programa: dois com o mesmo CLSID falham na conversao
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator { void P3(); [PreserveSig] int Padrao(int fluxo, int papel, out IMMDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice { [PreserveSig] int Ativar(ref Guid iid, int ctx, IntPtr p, out IAudioEndpointVolume v); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        void P3(); void P4(); void P5(); void P6(); void P7(); void P8();
        [PreserveSig] int GetMasterVolumeLevelScalar(out float n);
        void P10(); void P11(); void P12(); void P13(); void P14();
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
    }

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

    public static void Abrir()
    {
        BarraJanela b = new BarraJanela(); b.Show(); b.Iniciar();
    }

    // ---- funcoes puras (testadas em Teste) ----

    public static Color CorBateria(int pct)
    {
        return pct >= 70 ? Verde : pct >= 40 ? Amarelo : pct >= 20 ? Laranja : Vermelho;
    }

    // ---- sistema ----

    static bool Mudo()
    {
        try
        {
            IMMDevice d;
            ((IMMDeviceEnumerator)new MMDeviceEnumerator()).Padrao(0, 1, out d);
            Guid g = typeof(IAudioEndpointVolume).GUID; IAudioEndpointVolume v;
            d.Ativar(ref g, 23, IntPtr.Zero, out v);
            float n; bool m;
            v.GetMasterVolumeLevelScalar(out n); v.GetMute(out m);
            return m || n <= 0;
        }
        catch { return false; }
    }

    static string IconeRede()
    {
        if (!NetworkInterface.GetIsNetworkAvailable()) return "\uF384";
        foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
            if (n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.GetIPProperties().GatewayAddresses.Count > 0)
                return n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "\uE701" : "\uE839";
        return "\uEB55";
    }

    static string AreaTrabalho { get { return Pt ? "\u00C1rea de trabalho" : "Desktop"; } }

    static string NomeDe(Janela j)
    {
        if (j.Exe == "") return j.Titulo;
        string n;
        if (nomes.TryGetValue(j.Exe, out n)) return n;
        try { n = FileVersionInfo.GetVersionInfo(j.Exe).FileDescription; } catch { n = ""; }
        if (string.IsNullOrEmpty(n)) n = System.IO.Path.GetFileNameWithoutExtension(j.Exe);
        nomes[j.Exe] = n;
        return n;
    }

    // Chama a cada virada de minuto (um pouco depois, para cair no minuto novo).
    static void Minuto(Action a)
    {
        DispatcherTimer t = new DispatcherTimer { Interval = Falta() };
        t.Tick += delegate { a(); t.Interval = Falta(); };
        t.Start();
    }

    static TimeSpan Falta() { return TimeSpan.FromMilliseconds(60000 - (DateTime.Now.Second * 1000 + DateTime.Now.Millisecond) + 20); }

    static Brush Pincel(Color c) { SolidColorBrush b = new SolidColorBrush(c); b.Freeze(); return b; }

    static T Pos<T>(T e, double x, double y) where T : UIElement { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); return e; }

    // Fonte herdada pelos filhos (Grid e Border nao tem propriedades de fonte).
    static void Texto(DependencyObject e, double tamanho, FontWeight peso)
    {
        TextElement.SetFontFamily(e, Fonte); TextElement.SetFontSize(e, tamanho);
        TextElement.SetFontWeight(e, peso); TextElement.SetForeground(e, Brushes.White);
    }

    static TextBlock Glifo()
    {
        return new TextBlock { FontFamily = FonteIcone, FontSize = 14, FontWeight = FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };
    }

    // Item clicavel da barra: fundo transparente pega o clique, sombra suave para ler sobre qualquer fundo.
    static Border Item(UIElement c, Action clique)
    {
        c.Effect = new DropShadowEffect { BlurRadius = 2, ShadowDepth = 1, Direction = 270, Opacity = 0.65 };
        if (c is FrameworkElement) ((FrameworkElement)c).VerticalAlignment = VerticalAlignment.Center;
        Border b = new Border { Background = Brushes.Transparent, Padding = new Thickness(7, 0, 7, 0), Cursor = Cursors.Hand, Child = c };
        if (clique != null) b.MouseLeftButtonUp += delegate { clique(); };
        return b;
    }

    static void Rapido() { Win.Teclas(0x5B, 0x41); }
    static void Agenda() { Win.Teclas(0x5B, 0x4E); }

    // Os dois interruptores da foto, em DIP (janela de 34,4 de altura; o item comeca em 4,2).
    static FrameworkElement Interruptores()
    {
        ImageSource troca = Dock.Trocado("central");
        if (troca != null) return new Image { Source = troca, Width = 25.7, Height = 25.7, Margin = new Thickness(-1.45, 0, -1.45, 0) };
        Canvas c = new Canvas { Width = 22.8, Height = 26 };
        for (int i = 0; i < 2; i++)
        {
            double y = i == 0 ? 3 : 14.2;
            c.Children.Add(Pos(new Rectangle { Width = 22.8, Height = 8.8, RadiusX = 4.4, RadiusY = 4.4, Fill = Pincel(Color.FromRgb(0x7A, 0x7A, 0x7A)), Stroke = Pincel(Color.FromRgb(0xC8, 0xC8, 0xC8)), StrokeThickness = 1 }, 0, y));
            c.Children.Add(Pos(new Ellipse { Width = 5.4, Height = 5.4, Fill = Brushes.White }, i == 0 ? 15.9 : 1.3, y + 1.7));
        }
        return c;
    }

    // Itens da barra.txt (uma palavra por linha). Sem o arquivo: so bateria e central, como na foto.
    internal static List<string> LeItens(string[] linhas)
    {
        List<string> l = new List<string>();
        if (linhas == null) { l.Add("bateria"); l.Add("central"); return l; }
        foreach (string s in linhas) l.Add(s.Trim().ToLowerInvariant());
        return l;
    }

    static List<string> ItensDoArquivo()
    {
        string arq = System.IO.Path.Combine(Mac.Dados, "barra.txt");
        try { return LeItens(System.IO.File.Exists(arq) ? System.IO.File.ReadAllLines(arq) : null); }
        catch (Exception e) { Mac.Log("barra.txt: " + e.Message); return LeItens(null); }
    }

    // Corpo da bateria com o raio (carregando) ou as barras do nivel vazados.
    static Geometry CorpoBateria(int pct, bool carregando)
    {
        Geometry corpo = new RectangleGeometry(new Rect(0, 0.3, 20.9, 14.3), 2.4, 2.4), furo;
        if (carregando) furo = Geometry.Parse("M 11,3.2 L 7.8,7.9 L 10.2,7.9 L 9.4,11.9 L 13.2,7 L 10.8,7 Z");
        else
        {
            GeometryGroup g = new GeometryGroup();
            int n = pct >= 88 ? 4 : pct >= 63 ? 3 : pct >= 38 ? 2 : pct >= 13 ? 1 : 0;
            for (int i = 0; i < n; i++) g.Children.Add(new RectangleGeometry(new Rect(3.5 + 4 * i, 3.8, 1.8, 7.3)));
            furo = g;
        }
        return Geometry.Combine(corpo, furo, GeometryCombineMode.Exclude, null);
    }

    public static ContextMenu Menu()
    {
        ContextMenu m = new ContextMenu();
        m.Items.Add(Opcao(Pt ? "Ajustes do Visual Mac\u2026" : "Visual Mac settings\u2026", delegate { Ajustes.Alterna(); }));
        m.Items.Add(Opcao(Pt ? "Configura\u00E7\u00F5es" : "Settings", delegate { Mac.Abre("ms-settings:"); }));
        m.Items.Add(Opcao(Pt ? "Mostrar bandeja" : "Show system tray", delegate { Win.Bandeja(); }));
        m.Items.Add(Opcao(Pt ? "Fundo animado\u2026" : "Animated wallpaper\u2026", delegate { Fundo.Escolhe(); }));
        if (Fundo.Ligado) m.Items.Add(Opcao(Pt ? "Tirar fundo animado" : "Remove animated wallpaper", delegate { Fundo.Tira(); }));
        m.Items.Add(Opcao(Pt ? "Sair do Visual Mac" : "Quit Visual Mac", delegate { Application.Current.Shutdown(); }));
        return Dock.Claro(m);
    }

    static MenuItem Opcao(string t, Action a)
    {
        MenuItem i = new MenuItem { Header = t };
        i.Click += delegate { a(); };
        return i;
    }

    // ---- barra ----

    sealed class BarraJanela : Window
    {
        const double Alto = 34.4;
        readonly List<string> itens;
        TextBlock nome, volIco, redeIco, dataTxt;
        StackPanel icones;
        Border pilhaBorda;
        Path pilha, polo;
        int ultEstado = -1;
        string ultDica = "";
        bool revelada;
        DateTime? entrou;
        DispatcherTimer tTopo;

        public BarraJanela() : this(ItensDoArquivo()) { }

        public BarraJanela(List<string> quais)
        {
            itens = quais;
            Win.Enfeite(this);
            Background = null; Topmost = true;
            Left = 0; Top = 0; Width = SystemParameters.PrimaryScreenWidth; Height = Alto;
            Content = Monta();
        }

        Grid Monta()
        {
            nome = new TextBlock { FontWeight = FontWeights.Bold };
            volIco = Glifo(); redeIco = Glifo();
            dataTxt = new TextBlock();
            Canvas bat = new Canvas { Width = 24, Height = 26 };
            pilha = new Path(); polo = new Path { Data = new RectangleGeometry(new Rect(22.4, 3.3, 1.6, 8.3), 0.6, 0.6) };
            bat.Children.Add(pilha); bat.Children.Add(polo);
            pilhaBorda = Item(bat, Rapido);
            pilhaBorda.Padding = new Thickness(6, 0, 8.4, 0);
            Border ajustes = Item(Interruptores(), Central.Alterna);
            ajustes.Padding = new Thickness(6, 0, 6, 0);
            // direito abre a bandeja; com Shift, o menu
            ajustes.MouseRightButtonUp += delegate
            {
                if (GetAsyncKeyState(0x10) >= 0) { Win.Bandeja(); return; }
                Win.Traz(new WindowInteropHelper(this).Handle); // com foco, o menu fecha ao clicar fora
                Menu().IsOpen = true;
            };

            StackPanel esq = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
            if (itens.Contains("nome")) esq.Children.Add(Item(nome, null));
            StackPanel dir = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 7.2, 0) };
            if (itens.Contains("volume")) dir.Children.Add(Item(volIco, Rapido));
            if (itens.Contains("rede")) dir.Children.Add(Item(redeIco, Rapido));
            if (itens.Contains("bateria")) dir.Children.Add(pilhaBorda);
            if (itens.Contains("central")) dir.Children.Add(ajustes);
            if (itens.Contains("data")) dir.Children.Add(Item(dataTxt, Agenda));

            icones = dir;
            Grid g = new Grid { Height = 26, Margin = new Thickness(0, 4.2, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            Texto(g, 12, FontWeights.SemiBold);
            g.Children.Add(esq); g.Children.Add(dir);
            return new Grid { Children = { g } };
        }

        public void Atualiza() { Relogio(); Nome(); Sistema(); }

        void Relogio()
        {
            string s = DateTime.Now.ToString(Pt ? "ddd d 'de' MMM  HH:mm" : "ddd d MMM  HH:mm", CultureInfo.CurrentCulture);
            if (s != dataTxt.Text) dataTxt.Text = s;
        }

        void Nome()
        {
            if (!itens.Contains("nome")) return;
            Janela f = null;
            foreach (Janela j in Win.Janelas()) if (j.Ativa) { f = j; break; }
            string s = f == null ? AreaTrabalho : NomeDe(f);
            if (s != nome.Text) nome.Text = s;
        }

        void Sistema()
        {
            string v = Mudo() ? "\uE74F" : "\uE767";
            if (v != volIco.Text) volIco.Text = v;
            string r = IconeRede();
            if (r != redeIco.Text) redeIco.Text = r;
            Bateria();
        }

        void Bateria()
        {
            WinForms.PowerStatus p = WinForms.SystemInformation.PowerStatus;
            bool tem = (p.BatteryChargeStatus & WinForms.BatteryChargeStatus.NoSystemBattery) == 0;
            Visibility v = tem ? Visibility.Visible : Visibility.Collapsed;
            if (pilhaBorda.Visibility != v) pilhaBorda.Visibility = v;
            if (!tem) return;
            int pct = Math.Max(0, Math.Min(100, (int)Math.Round(p.BatteryLifePercent * 100)));
            Pilha(pct, p.PowerLineStatus == WinForms.PowerLineStatus.Online);
            string dica = pct + "%";
            if (p.BatteryLifeRemaining > 0)
                dica += " \u00B7 " + p.BatteryLifeRemaining / 3600 + " h " + p.BatteryLifeRemaining % 3600 / 60 + (Pt ? " min restantes" : " min left");
            if (dica != ultDica) { ultDica = dica; pilhaBorda.ToolTip = dica; }
        }

        public void Pilha(int pct, bool carregando)
        {
            int estado = pct * 2 + (carregando ? 1 : 0);
            if (estado == ultEstado) return;
            ultEstado = estado;
            pilha.Data = CorpoBateria(pct, carregando);
            pilha.Fill = polo.Fill = Pincel(CorBateria(pct));
        }

        // Ha uma janela embaixo dos icones da direita (os botoes dela ficariam tampados)?
        bool SobreJanela()
        {
            UpdateLayout();
            if (icones.ActualWidth <= 0) return false;
            Point a = icones.PointToScreen(new Point(0, 0)), z = icones.PointToScreen(new Point(icones.ActualWidth, icones.ActualHeight));
            return Win.Invade(a.X, a.Y, z.X, z.Y);
        }

        // Some quando uma janela cobre a tela ou chega embaixo dos icones; reaparece se o cursor encostar no topo por 700 ms.
        void AoMudar()
        {
            Nome();
            if (!Win.Coberta(this) && !SobreJanela()) { revelada = false; tTopo.Stop(); Show(); }
            else if (!revelada) { Hide(); tTopo.Start(); }
        }

        void Topo()
        {
            Point q = PointFromScreen(new Point(WinForms.Cursor.Position.X, WinForms.Cursor.Position.Y));
            if (!revelada)
            {
                bool noTopo = q.Y < 1 && q.X >= 0 && q.X < SystemParameters.PrimaryScreenWidth;
                if (!noTopo) entrou = null;
                else if (entrou == null) entrou = DateTime.Now;
                else if ((DateTime.Now - entrou.Value).TotalMilliseconds >= 700) { revelada = true; entrou = null; Show(); }
            }
            else if (q.Y > Alto) { revelada = false; Hide(); }
        }

        public void Reposiciona() { Left = 0; Top = 0; Width = SystemParameters.PrimaryScreenWidth; }

        public void Iniciar()
        {
            Atualiza();
            Win.Mudou += AoMudar;
            NetworkChange.NetworkAvailabilityChanged += delegate { Dispatcher.BeginInvoke((Action)Sistema); };
            NetworkChange.NetworkAddressChanged += delegate { Dispatcher.BeginInvoke((Action)Sistema); };
            SystemEvents.PowerModeChanged += delegate { Dispatcher.BeginInvoke((Action)Sistema); };
            SystemEvents.DisplaySettingsChanged += delegate { Dispatcher.BeginInvoke((Action)Reposiciona); };
            Minuto(Relogio);
            DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            t.Tick += delegate { Sistema(); };
            t.Start();
            tTopo = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            tTopo.Tick += delegate { Topo(); };
            AoMudar();
        }
    }

    // ---- testes e prova ----

    public static void Teste()
    {
        Mac.Confere(CorBateria(70) == Verde && CorBateria(69) == Amarelo && CorBateria(40) == Amarelo && CorBateria(39) == Laranja && CorBateria(20) == Laranja && CorBateria(19) == Vermelho, "cor da bateria nos limites 70/40/20");
        Mac.Confere(string.Join(",", LeItens(null).ToArray()) == "bateria,central" && LeItens(new[] { " Data ", "nome" }).Contains("data"), "barra.txt: padrao e palavras");
        Mac.Confere(CorpoBateria(100, true).Bounds.Width > 20 && CorpoBateria(10, false).GetArea() > CorpoBateria(100, false).GetArea(), "bateria: furos por nivel");
    }

    public static void Prova(string pasta)
    {
        BarraJanela b = new BarraJanela(LeItens(null)); b.Pilha(100, true); // como na foto
        Grid raiz = (Grid)b.Content; b.Content = null;
        Grid fundo = new Grid { Width = 1536, Height = 34.4, Background = Brushes.Black };
        fundo.Children.Add(raiz);
        Mac.Grava(fundo, System.IO.Path.Combine(pasta, "barra.png"), 1.25);

    }
}
