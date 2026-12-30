using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

// Barra superior e calendario de area de trabalho. So WPF por codigo, C# 5.
static class Barra
{
    const double CalW = 374, CalH = 370;
    static readonly Color Verde = Color.FromRgb(0x30, 0xD1, 0x58), Amarelo = Color.FromRgb(0xFF, 0xD6, 0x0A);
    static readonly Color Laranja = Color.FromRgb(0xFF, 0x9F, 0x0A), Vermelho = Color.FromRgb(0xFF, 0x45, 0x3A);
    static readonly FontFamily Fonte = new FontFamily("Segoe UI Variable Text, Segoe UI");
    static readonly FontFamily FonteIcone = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
    static readonly bool Pt = CultureInfo.CurrentCulture.Name.StartsWith("pt", StringComparison.Ordinal);
    static readonly string Arquivo = System.IO.Path.Combine(Mac.Dados, "calendario.txt");
    static readonly Dictionary<string, string> nomes = new Dictionary<string, string>();

    // Volume: IAudioEndpointVolume. Os metodos nao usados so ocupam a posicao certa da vtable.
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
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

    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr depois, int x, int y, int cx, int cy, uint f);

    public static void Abrir()
    {
        BarraJanela b = new BarraJanela(); b.Show(); b.Iniciar();
        CalendarioJanela c = new CalendarioJanela(); c.Iniciar(); c.Show(); c.Fundo();
    }

    // ---- funcoes puras (testadas em Teste) ----

    // 42 posicoes; 0 fora do mes. Primeira coluna = primeiro dia da semana.
    public static int[] Grade(int ano, int mes, DayOfWeek primeiro)
    {
        int[] g = new int[42];
        int vazios = ((int)new DateTime(ano, mes, 1).DayOfWeek - (int)primeiro + 7) % 7;
        int dias = DateTime.DaysInMonth(ano, mes);
        for (int i = 0; i < 42; i++) { int d = i - vazios + 1; g[i] = d >= 1 && d <= dias ? d : 0; }
        return g;
    }

    public static Color CorBateria(int pct)
    {
        return pct >= 70 ? Verde : pct >= 40 ? Amarelo : pct >= 20 ? Laranja : Vermelho;
    }

    // Le "x;y" (cultura invariante). Invalido ou fora da tela volta para (16,52).
    public static Point LerPos(string texto, Rect tela)
    {
        double x, y;
        if (texto != null)
        {
            string[] p = texto.Split(';');
            if (p.Length == 2
                && double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y))
                return Valida(x, y, tela);
        }
        return new Point(16, 52);
    }

    static Point Valida(double x, double y, Rect t)
    {
        return x >= t.Left && y >= t.Top && x + CalW <= t.Right && y + CalH <= t.Bottom ? new Point(x, y) : new Point(16, 52);
    }

    static Rect Virtual()
    {
        return new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
    }

    static string LeTexto()
    {
        try { return System.IO.File.ReadAllText(Arquivo); } catch { return null; }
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
        c.Effect = new DropShadowEffect { BlurRadius = 4, ShadowDepth = 0, Opacity = 0.7 };
        if (c is FrameworkElement) ((FrameworkElement)c).VerticalAlignment = VerticalAlignment.Center;
        Border b = new Border { Background = Brushes.Transparent, Padding = new Thickness(7, 0, 7, 0), Cursor = Cursors.Hand, Child = c };
        if (clique != null) b.MouseLeftButtonUp += delegate { clique(); };
        return b;
    }

    static void Rapido() { Win.Teclas(0x5B, 0x41); }
    static void Agenda() { Win.Teclas(0x5B, 0x4E); }

    static Canvas Interruptores()
    {
        Canvas c = new Canvas { Width = 18, Height = 14 };
        c.Children.Add(Pos(new Rectangle { Width = 17, Height = 5, RadiusX = 2.5, RadiusY = 2.5, Stroke = Brushes.White, StrokeThickness = 1.2 }, 0.5, 1.5));
        c.Children.Add(Pos(new Ellipse { Width = 4, Height = 4, Fill = Brushes.White }, 10, 2));
        c.Children.Add(Pos(new Rectangle { Width = 17, Height = 5, RadiusX = 2.5, RadiusY = 2.5, Stroke = Brushes.White, StrokeThickness = 1.2 }, 0.5, 8.5));
        c.Children.Add(Pos(new Ellipse { Width = 4, Height = 4, Fill = Brushes.White }, 3, 9));
        return c;
    }

    static ContextMenu Menu()
    {
        ContextMenu m = new ContextMenu();
        m.Items.Add(Opcao(Pt ? "Configura\u00E7\u00F5es" : "Settings", delegate { Mac.Abre("ms-settings:"); }));
        m.Items.Add(Opcao(Pt ? "Mostrar bandeja" : "Show system tray", delegate { Win.Teclas(0x5B, 0x42); }));
        m.Items.Add(Opcao(Pt ? "Sair do Visual Mac" : "Quit Visual Mac", delegate { Application.Current.Shutdown(); }));
        return m;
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
        TextBlock nome, volIco, redeIco, pilhaTxt, dataTxt;
        Border pilhaBorda;
        Rectangle preench;
        Path raio;
        int ultPct = -1;
        string ultDica = "";
        bool revelada;
        DateTime? entrou;
        DispatcherTimer tTopo;

        public BarraJanela()
        {
            Win.Enfeite(this);
            Background = null; Topmost = true;
            Left = 0; Top = 0; Width = SystemParameters.PrimaryScreenWidth; Height = 26;
            Content = Monta();
        }

        Grid Monta()
        {
            nome = new TextBlock { FontWeight = FontWeights.Bold };
            volIco = Glifo(); redeIco = Glifo();
            dataTxt = new TextBlock();
            pilhaTxt = new TextBlock { Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            Canvas pilha = new Canvas { Width = 26, Height = 13, VerticalAlignment = VerticalAlignment.Center };
            preench = new Rectangle { Height = 9, RadiusX = 1.5, RadiusY = 1.5, Width = 0 };
            raio = new Path { Data = Geometry.Parse("M 13,0.5 L 6,7.5 L 10.5,7.5 L 9,12.5 L 16.5,5.5 L 12,5.5 Z"), Fill = Brushes.White, Visibility = Visibility.Collapsed };
            pilha.Children.Add(Pos(new Rectangle { Width = 23, Height = 12, RadiusX = 3, RadiusY = 3, Stroke = Brushes.White }, 0.5, 0.5));
            pilha.Children.Add(Pos(preench, 2.5, 2));
            pilha.Children.Add(Pos(new Rectangle { Width = 2, Height = 4.5, RadiusX = 1, RadiusY = 1, Fill = Brushes.White }, 23.5, 4.25));
            pilha.Children.Add(raio);
            StackPanel bat = new StackPanel { Orientation = Orientation.Horizontal };
            bat.Children.Add(pilha); bat.Children.Add(pilhaTxt);
            pilhaBorda = Item(bat, Rapido);
            Border ajustes = Item(Interruptores(), Rapido);
            ajustes.ContextMenu = Menu();
            ajustes.MouseRightButtonDown += delegate { Win.Traz(new WindowInteropHelper(this).Handle); }; // com foco, o menu fecha ao clicar fora

            StackPanel esq = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
            esq.Children.Add(Item(nome, null));
            StackPanel dir = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            dir.Children.Add(Item(volIco, Rapido));
            dir.Children.Add(Item(redeIco, Rapido));
            dir.Children.Add(pilhaBorda);
            dir.Children.Add(ajustes);
            dir.Children.Add(Item(dataTxt, Agenda));

            Grid g = new Grid();
            Texto(g, 13, FontWeights.SemiBold);
            g.Children.Add(esq); g.Children.Add(dir);
            return g;
        }

        public void Atualiza() { Relogio(); Nome(); Sistema(); }

        void Relogio()
        {
            string s = DateTime.Now.ToString(Pt ? "ddd d 'de' MMM  HH:mm" : "ddd d MMM  HH:mm", CultureInfo.CurrentCulture);
            if (s != dataTxt.Text) dataTxt.Text = s;
        }

        void Nome()
        {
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
            if (pct != ultPct)
            {
                ultPct = pct;
                pilhaTxt.Text = pct + "%";
                preench.Width = 18.0 * pct / 100;
                preench.Fill = Pincel(CorBateria(pct));
            }
            Visibility r = p.PowerLineStatus == WinForms.PowerLineStatus.Online ? Visibility.Visible : Visibility.Collapsed;
            if (raio.Visibility != r) raio.Visibility = r;
            string dica = pct + "%";
            if (p.BatteryLifeRemaining > 0)
                dica += " \u00B7 " + p.BatteryLifeRemaining / 3600 + " h " + p.BatteryLifeRemaining % 3600 / 60 + (Pt ? " min restantes" : " min left");
            if (dica != ultDica) { ultDica = dica; pilhaBorda.ToolTip = dica; }
        }

        // Some quando a janela da frente cobre a tela; reaparece se o cursor encostar no topo por 700 ms.
        void AoMudar()
        {
            Nome();
            if (!Win.Coberta(this)) { revelada = false; tTopo.Stop(); Show(); }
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
            else if (q.Y > 26) { revelada = false; Hide(); }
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

    // ---- calendario ----

    sealed class CalendarioJanela : Window
    {
        TextBlock hora, data, mes;
        UniformGrid dias;
        DateTime dia;

        public CalendarioJanela()
        {
            Win.Enfeite(this);
            Background = null; Width = CalW; Height = CalH;
            Content = Cartao();
        }

        Border Cartao()
        {
            hora = new TextBlock { FontSize = 60, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, -8, 0, 0) };
            data = new TextBlock { FontSize = 15, Opacity = 0.85, Margin = new Thickness(0, 2, 0, 0) };
            mes = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Vermelho), Margin = new Thickness(0, 14, 0, 6) };
            UniformGrid cab = new UniformGrid { Columns = 7 };
            DayOfWeek primeiro = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
            string[] sigla = CultureInfo.CurrentCulture.DateTimeFormat.ShortestDayNames;
            for (int i = 0; i < 7; i++)
                cab.Children.Add(new TextBlock { Text = sigla[((int)primeiro + i) % 7], FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromArgb(0x99, 255, 255, 255)), HorizontalAlignment = HorizontalAlignment.Center });
            dias = new UniformGrid { Columns = 7 };
            StackPanel sp = new StackPanel();
            sp.Children.Add(hora); sp.Children.Add(data); sp.Children.Add(mes); sp.Children.Add(cab); sp.Children.Add(dias);
            Border b = new Border
            {
                Width = CalW, Height = CalH, CornerRadius = new CornerRadius(24),
                Background = new SolidColorBrush(Color.FromArgb(199, 24, 28, 38)),
                Padding = new Thickness(22, 18, 22, 0), Child = sp
            };
            Texto(b, 13, FontWeights.Normal);
            b.MouseLeftButtonDown += delegate { DragMove(); Salva(); Fundo(); };
            return b;
        }

        void Monta(DateTime n)
        {
            dias.Children.Clear();
            foreach (int d in Grade(n.Year, n.Month, CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek))
            {
                Grid c = new Grid { Height = 28 };
                if (d == n.Day) c.Children.Add(new Ellipse { Width = 28, Height = 28, Fill = new SolidColorBrush(Vermelho), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                c.Children.Add(new TextBlock { Text = d > 0 ? d.ToString(CultureInfo.InvariantCulture) : "", FontSize = 13, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                dias.Children.Add(c);
            }
        }

        public void Atualiza()
        {
            DateTime n = DateTime.Now;
            string h = n.ToString("HH:mm");
            if (h != hora.Text) hora.Text = h;
            if (n.Date == dia) return;
            dia = n.Date;
            data.Text = n.ToString(Pt ? "dddd, d 'de' MMMM" : "D", CultureInfo.CurrentCulture);
            mes.Text = n.ToString("MMMM", CultureInfo.CurrentCulture).ToUpper(CultureInfo.CurrentCulture);
            Monta(n);
        }

        // Fica atras de todas as janelas (nunca Topmost).
        public void Fundo() { SetWindowPos(new WindowInteropHelper(this).Handle, (IntPtr)1, 0, 0, 0, 0, 0x13); }

        void Salva()
        {
            try { System.IO.File.WriteAllText(Arquivo, string.Format(CultureInfo.InvariantCulture, "{0};{1}", Left, Top)); }
            catch { }
        }

        public void Reposiciona()
        {
            Point p = Valida(Left, Top, Virtual());
            Left = p.X; Top = p.Y;
        }

        public void Iniciar()
        {
            Atualiza();
            Point p = LerPos(LeTexto(), Virtual());
            Left = p.X; Top = p.Y;
            Win.Mudou += Fundo;
            Minuto(Atualiza);
            SystemEvents.DisplaySettingsChanged += delegate { Dispatcher.BeginInvoke((Action)Reposiciona); };
        }
    }

    // ---- testes e prova ----

    static int Dias(int[] g)
    {
        int n = 0;
        foreach (int d in g) if (d > 0) n++;
        return n;
    }

    static bool Eq(Point p, double x, double y) { return p.X == x && p.Y == y; }

    public static void Teste()
    {
        Rect tela = new Rect(0, 0, 1920, 1080);
        int[] dez = Grade(2026, 12, DayOfWeek.Sunday);
        Mac.Confere(dez.Length == 42 && Dias(dez) == 31 && dez[2] == 1 && dez[32] == 31, "dezembro 2026 com domingo primeiro (dia 1 terca)");
        Mac.Confere(Dias(Grade(2028, 2, DayOfWeek.Sunday)) == 29, "fevereiro 2028 bissexto");
        int[] seg = Grade(2026, 12, DayOfWeek.Monday);
        Mac.Confere(seg[0] == 0 && seg[1] == 1 && Dias(seg) == 31, "semana comeca na segunda");
        Mac.Confere(CorBateria(70) == Verde && CorBateria(69) == Amarelo && CorBateria(40) == Amarelo && CorBateria(39) == Laranja && CorBateria(20) == Laranja && CorBateria(19) == Vermelho, "cor da bateria nos limites 70/40/20");
        Mac.Confere(Eq(LerPos("1000;200", tela), 1000, 200), "posicao valida");
        Mac.Confere(Eq(LerPos("lixo", tela), 16, 52), "posicao invalida volta ao padrao");
        Mac.Confere(Eq(LerPos("1000", tela), 16, 52), "posicao sem separador volta ao padrao");
        Mac.Confere(Eq(LerPos("1,5;2", tela), 16, 52), "decimal com virgula volta ao padrao");
        Mac.Confere(Eq(LerPos("NaN;2", tela), 16, 52), "NaN volta ao padrao");
        Mac.Confere(Eq(LerPos(null, tela), 16, 52), "sem arquivo volta ao padrao");
        Mac.Confere(Eq(LerPos("5000;200", tela), 16, 52), "fora da tela volta ao padrao");
        Mac.Confere(Eq(LerPos("1900;200", tela), 16, 52), "cartao passando da borda direita volta ao padrao");
        Mac.Confere(Eq(LerPos("-10;20", tela), 16, 52), "negativo fora da tela volta ao padrao");
    }

    public static void Prova(string pasta)
    {
        BarraJanela b = new BarraJanela(); b.Atualiza();
        Grid raiz = (Grid)b.Content; b.Content = null;
        raiz.VerticalAlignment = VerticalAlignment.Top; raiz.Height = 26;
        Grid fundo = new Grid { Width = 1536, Height = 60, Background = new SolidColorBrush(Color.FromRgb(0x87, 0xCE, 0xEB)) };
        fundo.Children.Add(raiz);
        Mac.Grava(fundo, System.IO.Path.Combine(pasta, "barra.png"), 1);

        CalendarioJanela c = new CalendarioJanela(); c.Atualiza();
        Border card = (Border)c.Content; c.Content = null;
        Mac.Grava(card, System.IO.Path.Combine(pasta, "calendario.png"));
    }
}
