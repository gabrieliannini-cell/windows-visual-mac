using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

// Calendario com agenda, limites do Claude e consumo. Medidas em unidades do WPF (px da tela / 1.25 nas fotos).
static class Widgets
{
    public static Action AoClicarCalendario = null;

    static readonly bool Pt = CultureInfo.CurrentCulture.Name.StartsWith("pt", StringComparison.Ordinal);
    static readonly CultureInfo Cultura = Pt ? CultureInfo.CurrentCulture : CultureInfo.GetCultureInfo("en-US");
    static readonly Color Vermelho = Color.FromRgb(0xFF, 0x45, 0x3A), Laranja = Color.FromRgb(0xFF, 0x9F, 0x0A);
    static readonly Color Verde = Color.FromRgb(0x30, 0xD1, 0x58), Azul = Color.FromRgb(0x0A, 0x84, 0xFF);

    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr depois, int x, int y, int cx, int cy, uint f);
    [DllImport("user32.dll", EntryPoint = "GetWindow")] static extern IntPtr Vizinha(IntPtr h, uint c);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);

    // ---- dados e contas puras (testadas em Teste) ----

    sealed class Evento { public DateTime Ini, Fim; public bool DiaInteiro; public string Titulo; }
    sealed class Faixa { public string Tipo, Nome, Renova; public double Usado; }
    sealed class Limites { public double Atualizado; public List<Faixa> Faixas = new List<Faixa>(); }
    struct Item { public string Nome, Valor; public Color Cor; }

    static Dictionary<string, object> Objeto(string texto)
    {
        try { return new JavaScriptSerializer().DeserializeObject(texto) as Dictionary<string, object>; }
        catch { return null; }
    }

    static object Campo(Dictionary<string, object> o, string n) { object v; return o != null && o.TryGetValue(n, out v) ? v : null; }

    static double? Num(object v) { return v is int || v is long || v is decimal || v is double ? (double?)Convert.ToDouble(v, CultureInfo.InvariantCulture) : null; }

    static bool Data(object dia, object hora, out DateTime d)
    {
        return DateTime.TryParseExact(dia + " " + hora, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out d);
    }

    // eventos.json de programas/Dados/sincronizar.py. Item torto e ignorado.
    static List<Evento> LerEventos(string texto)
    {
        List<Evento> l = new List<Evento>();
        object[] a = Campo(Objeto(texto), "eventos") as object[];
        if (a == null) return l;
        foreach (object x in a)
        {
            Dictionary<string, object> o = x as Dictionary<string, object>;
            Evento e = new Evento { Titulo = Campo(o, "titulo") as string ?? "" };
            object dia = Campo(o, "dia"), ini = Campo(o, "ini");
            e.DiaInteiro = ini == null;
            if (!Data(dia, ini ?? "00:00", out e.Ini)) continue;
            if (e.DiaInteiro) e.Fim = e.Ini.Date.AddDays(1);
            else if (!Data(Campo(o, "fim_dia") ?? dia, Campo(o, "fim"), out e.Fim) || e.Fim < e.Ini) e.Fim = e.Ini;
            l.Add(e);
        }
        l.Sort(delegate(Evento p, Evento q) { return p.Ini.CompareTo(q.Ini); });
        return l;
    }

    static List<Evento> Proximos(List<Evento> todos, DateTime agora, int n)
    {
        List<Evento> l = new List<Evento>();
        foreach (Evento e in todos)
            if (l.Count < n && (e.Fim > agora || (e.Fim == e.Ini && e.Ini >= agora))) l.Add(e);
        return l;
    }

    // Dias com bolinha. Termino a meia-noite nao conta o dia seguinte.
    static HashSet<DateTime> Marcados(List<Evento> todos)
    {
        HashSet<DateTime> s = new HashSet<DateTime>();
        foreach (Evento e in todos)
        {
            DateTime ult = e.Fim > e.Ini ? e.Fim.AddTicks(-1).Date : e.Ini.Date;
            for (DateTime d = e.Ini.Date; d <= ult && (d - e.Ini.Date).Days < 62; d = d.AddDays(1)) s.Add(d);
        }
        return s;
    }

    static string Quando(Evento e, DateTime agora)
    {
        DateTime d = e.Ini.Date;
        string dia = d <= agora.Date ? (Pt ? "Hoje" : "Today") : d == agora.Date.AddDays(1) ? (Pt ? "Amanh\u00E3" : "Tomorrow") : d.ToString(Pt ? "dd'/'MM" : "MMM d", Cultura);
        return dia + ", " + (e.DiaInteiro ? (Pt ? "dia inteiro" : "all day") : e.Ini.ToString("HH:mm", CultureInfo.InvariantCulture) + " \u2013 " + e.Fim.ToString("HH:mm", CultureInfo.InvariantCulture));
    }

    // Semanas de 7 posicoes, domingo primeiro; 0 fora do mes.
    public static List<int> Grade(int ano, int mes)
    {
        List<int> g = new List<int>();
        for (int i = (int)new DateTime(ano, mes, 1).DayOfWeek; i > 0; i--) g.Add(0);
        for (int d = 1; d <= DateTime.DaysInMonth(ano, mes); d++) g.Add(d);
        while (g.Count % 7 != 0) g.Add(0);
        return g;
    }

    static Limites LerLimites(string texto)
    {
        Dictionary<string, object> o = Objeto(texto);
        double? at = Num(Campo(o, "atualizado"));
        object[] a = Campo(o, "janelas") as object[];
        if (at == null || a == null) return null;
        Limites l = new Limites { Atualizado = at.Value };
        foreach (object x in a)
        {
            Dictionary<string, object> j = x as Dictionary<string, object>;
            double? u = Num(Campo(j, "usado"));
            if (u != null) l.Faixas.Add(new Faixa { Usado = u.Value, Tipo = Campo(j, "tipo") as string, Nome = Campo(j, "nome") as string, Renova = Campo(j, "renova") as string });
        }
        return l.Faixas.Count > 0 ? l : null;
    }

    static string Rotulo(Faixa f)
    {
        if (f.Tipo == "session") return Pt ? "Sess\u00E3o de 5 horas" : "5-hour session";
        if (f.Tipo == "weekly_all") return Pt ? "Semana, todos os modelos" : "Week, all models";
        if (f.Tipo == "weekly_scoped") return (Pt ? "Semana" : "Week") + (string.IsNullOrEmpty(f.Nome) ? "" : ", " + f.Nome);
        return Pt ? "Limite" : "Limit";
    }

    // Percentual e texto de renovacao; se a data ja passou, 0% e aviso.
    static int Resumo(Faixa f, DateTime agora, out string renova)
    {
        DateTimeOffset o;
        renova = "";
        if (f.Renova != null && DateTimeOffset.TryParse(f.Renova, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out o))
        {
            DateTime d = o.LocalDateTime;
            if (d <= agora) { renova = Pt ? "Renovou, aguardando atualiza\u00E7\u00E3o" : "Reset, waiting for update"; return 0; }
            string h = d.ToString("HH:mm", CultureInfo.InvariantCulture);
            if (d.Date == agora.Date) renova = (Pt ? "Renova hoje \u00E0s " : "Resets today at ") + h;
            else if (d.Date == agora.Date.AddDays(1)) renova = (Pt ? "Renova amanh\u00E3 \u00E0s " : "Resets tomorrow at ") + h;
            else if (Pt) renova = "Renova " + "dom seg ter qua qui sex s\u00E1b".Split(' ')[(int)d.DayOfWeek] + "., " + d.Day + " de " + "jan fev mar abr mai jun jul ago set out nov dez".Split(' ')[d.Month - 1] + "., \u00E0s " + h;
            else renova = "Resets " + d.ToString("ddd, MMM d", Cultura) + " at " + h;
        }
        return (int)Math.Max(0, Math.Min(9999, Math.Round(f.Usado, MidpointRounding.AwayFromZero)));
    }

    static string Rodape(double atualizado, double agora, out bool atrasado)
    {
        double idade = agora - atualizado;
        atrasado = idade > 15 * 60000;
        double min = Math.Max(0, Math.Floor(idade / 60000));
        string q = min < 120 ? min + " min" : Math.Floor(min / 60) + " h";
        if (Pt) return (atrasado ? "Desatualizado" : "Atualizado") + " h\u00E1 " + q;
        return (atrasado ? "Outdated, updated " : "Updated ") + q + " ago";
    }

    // consumo.json -> 4 itens; valor ausente ou dado parado ha mais de 30 s vira traco.
    static Item[] Consumo(string texto, double agora)
    {
        Dictionary<string, object> o = Objeto(texto);
        double? at = Num(Campo(o, "atualizado"));
        if (at == null || !(agora - at.Value < 30000)) o = null;
        string[] nome = { "CPU", "GPU", Pt ? "MEM" : "RAM", "TEMP" }, chave = { "cpu", "gpu", "mem", "temp" };
        Item[] r = new Item[4];
        for (int i = 0; i < 4; i++)
        {
            double? v = Num(Campo(o, chave[i]));
            r[i] = new Item { Nome = nome[i], Valor = "\u2013", Cor = Colors.White };
            if (v == null) continue;
            double n = Math.Round(v.Value, MidpointRounding.AwayFromZero);
            r[i].Valor = n.ToString(CultureInfo.InvariantCulture) + (i < 3 ? "%" : "\u00B0");
            r[i].Cor = n >= (i < 3 ? 90 : 95) ? Vermelho : n >= (i < 3 ? 75 : 80) ? Laranja : Colors.White;
        }
        return r;
    }

    // "x;y" em px da tela. Invalido ou fora de todos os monitores devolve o padrao.
    static System.Drawing.Point LerPos(string texto, System.Drawing.Rectangle[] telas, System.Drawing.Point padrao)
    {
        int x, y;
        string[] p = (texto ?? "").Split(';');
        if (p.Length == 2 && int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out x) && int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out y))
            foreach (System.Drawing.Rectangle r in telas)
                if (x >= r.Left - 100 && x < r.Right - 100 && y >= r.Top && y < r.Bottom - 40) return new System.Drawing.Point(x, y);
        return padrao;
    }

    static double AgoraMs() { return (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds; }

    // ---- desenho ----

    static Brush Pincel(Color c, double a = 1)
    {
        SolidColorBrush b = new SolidColorBrush(Color.FromArgb((byte)Math.Round(a * 255), c.R, c.G, c.B)); b.Freeze(); return b;
    }

    static T Poe<T>(Canvas c, T e, double x, double y) where T : UIElement { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); return e; }

    static void Caixa(Canvas c, double x, double y, double w, double h, double raio, Brush cor)
    {
        Poe(c, new Rectangle { Width = w, Height = h, RadiusX = raio, RadiusY = raio, Fill = cor }, x, y);
    }

    const double REFORCO = 0.75;

    static TextBlock Bloco(string s, double tam, FontWeight peso, Brush cor, bool tabular = true)
    {
        TextBlock t = new TextBlock { Text = s, FontFamily = Mac.Fonte, FontSize = tam, FontWeight = peso, Foreground = cor };
        if (tabular) Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular);
        // O WPF afina a borda das letras claras sobre escuro. Uma copia por baixo devolve a espessura; por isso
        // a transparencia da cor vai para o elemento inteiro, senao a copia clarearia o miolo tambem.
        Color k = ((SolidColorBrush)cor).Color;
        t.Opacity = k.A / 255.0; k.A = 255;
        t.Foreground = Pincel(k);
        t.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = k, BlurRadius = 0, ShadowDepth = 0, Opacity = t.Opacity < 1 ? REFORCO / 2 : REFORCO };
        t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return t;
    }

    // Escreve com a linha de base em "base". alinha: 0 comeca em x, 0.5 centraliza em x. Devolve a largura.
    static double Escreve(Canvas c, string s, double tam, FontWeight peso, Brush cor, double x, double @base, double alinha = 0, bool tabular = true)
    {
        TextBlock t = Bloco(s, tam, peso, cor, tabular);
        double w = t.DesiredSize.Width;
        Poe(c, t, x - w * alinha, @base - t.BaselineOffset);
        return w;
    }

    // letter-spacing: o WPF nao tem, entao vai letra por letra; o avanco sai do par, para manter o kerning.
    static double Espacado(Canvas c, string s, double tam, Brush cor, double x, double @base, double espaco)
    {
        for (int i = 0; i < s.Length; i++)
        {
            Escreve(c, s.Substring(i, 1), tam, FontWeights.SemiBold, cor, x, @base);
            x += espaco + (i + 1 < s.Length
                ? Bloco(s.Substring(i, 2), tam, FontWeights.SemiBold, cor).DesiredSize.Width - Bloco(s.Substring(i + 1, 1), tam, FontWeights.SemiBold, cor).DesiredSize.Width
                : Bloco(s.Substring(i, 1), tam, FontWeights.SemiBold, cor).DesiredSize.Width);
        }
        return x;
    }

    static Border Cartao(Canvas c, double w, double h, double raio)
    {
        c.Width = w; c.Height = h;
        Grid g = new Grid();
        // borda de 1 px da tela por cima do fundo, como o inset .5px do original
        g.Children.Add(c);
        g.Children.Add(new Border { CornerRadius = new CornerRadius(raio), BorderThickness = new Thickness(0.8), BorderBrush = Pincel(Colors.White, 0.137), IsHitTestVisible = false });
        return new Border { Width = w, Height = h, CornerRadius = new CornerRadius(raio), Background = Pincel(Color.FromRgb(28, 28, 34), 0.72), Child = g };
    }

    static Border DesenhaCalendario(DateTime n, List<Evento> eventos)
    {
        Canvas c = new Canvas();
        Brush branco = Brushes.White;
        Espacado(c, n.ToString("HH:mm", CultureInfo.InvariantCulture), 54, branco, 20, 64.4, -0.035 * 54);
        Escreve(c, n.ToString(Pt ? "dddd, d 'de' MMMM" : "dddd, MMMM d", Cultura), 15, FontWeights.Normal, Pincel(Colors.White, 0.85), 20, 90.4, 0, false);
        Espacado(c, n.ToString("MMMM", Cultura).ToUpper(Cultura), 12, Pincel(Vermelho), 20, 122.8, 0.08 * 12);

        const double col = 260.0 / 7;
        for (int i = 0; i < 7; i++)
            Escreve(c, Cultura.DateTimeFormat.DayNames[i].Substring(0, 1).ToUpper(Cultura), 11, FontWeights.SemiBold, Pincel(Colors.White, 0.6), 20 + col * (i + 0.5), 141.6, 0.5);

        HashSet<DateTime> marcados = Marcados(eventos);
        List<int> grade = Grade(n.Year, n.Month);
        for (int i = 0; i < grade.Count; i++)
        {
            int d = grade[i];
            if (d == 0) continue;
            double cx = 20 + col * (i % 7 + 0.5), topo = 148.6 + 26 * (i / 7);
            if (d == n.Day) Poe(c, new Ellipse { Width = 24, Height = 24, Fill = Pincel(Vermelho) }, cx - 12, topo + 1);
            Escreve(c, d.ToString(CultureInfo.InvariantCulture), 13, d == n.Day ? FontWeights.SemiBold : FontWeights.Medium, branco, cx, topo + 17.8, 0.5);
            if (marcados.Contains(new DateTime(n.Year, n.Month, d))) Poe(c, new Ellipse { Width = 4, Height = 4, Fill = Pincel(Colors.White, 0.55) }, cx - 2, topo + 23);
        }

        double y = 148 + 26 * (grade.Count / 7), alt = y + 18;
        List<Evento> prox = Proximos(eventos, n, 3);
        if (prox.Count > 0)
        {
            y += 12.4;
            Caixa(c, 20, y, 260, 0.8, 0, Pincel(Colors.White, 0.2));
            y += 12.1;
            foreach (Evento e in prox)
            {
                Caixa(c, 20, y, 3, 32.8, 1.5, Pincel(Azul));
                TextBlock t = Bloco(e.Titulo.Replace('\n', ' '), 13, FontWeights.SemiBold, branco);
                t.Width = 248; t.TextTrimming = TextTrimming.CharacterEllipsis;
                Poe(c, t, 32, y + 13.2 - t.BaselineOffset);
                Escreve(c, Quando(e, n), 12, FontWeights.Normal, Pincel(Colors.White, 0.72), 32, y + 29.2);
                y += 41.6;
            }
            alt = y - 41.6 + 32.8 + 19;
        }
        return Cartao(c, 300, alt, 22);
    }

    static Border DesenhaLimites(Limites l, DateTime agora, double agoraMs)
    {
        Canvas c = new Canvas();
        Espacado(c, Pt ? "LIMITES DO CLAUDE" : "CLAUDE LIMITS", 12, Pincel(Vermelho), 20, 29.6, 0.08 * 12);
        double y = 33; // fim do titulo
        if (l == null)
        {
            Escreve(c, Pt ? "Aguardando dados do Claude" : "Waiting for Claude data", 11, FontWeights.Normal, Pincel(Colors.White, 0.6), 20, y + 37.2);
            Caixa(c, 20, y + 16, 260, 0.8, 0, Pincel(Colors.White, 0.2));
            return Cartao(c, 300, y + 16 + 24 + 18, 22);
        }
        foreach (Faixa f in l.Faixas)
        {
            y += 16;
            string renova;
            int pct = Resumo(f, agora, out renova);
            Escreve(c, Rotulo(f), 13, FontWeights.SemiBold, Pincel(Colors.White, 0.9), 20, y + 12.6);
            double x = Espacado(c, pct + "%", 34, Brushes.White, 20, y + 47.4, -0.03 * 34);
            Escreve(c, Pt ? "usado" : "used", 12, FontWeights.Normal, Pincel(Colors.White, 0.7), x + 3, y + 47.4, 0, false);
            Caixa(c, 20, y + 60, 260, 4, 2, Pincel(Colors.White, 0.14));
            if (pct > 0) Caixa(c, 20, y + 60, 260 * Math.Min(pct, 100) / 100.0, 4, 2, Pincel(pct >= 90 ? Vermelho : pct >= 75 ? Laranja : Verde));
            Escreve(c, renova, 12, FontWeights.Normal, Pincel(Colors.White, 0.72), 20, y + 81.6);
            y += 85;
        }
        y += 17;
        Caixa(c, 20, y, 260, 0.8, 0, Pincel(Colors.White, 0.2));
        bool atrasado;
        string r = Rodape(l.Atualizado, agoraMs, out atrasado);
        Escreve(c, r, 11, FontWeights.Normal, atrasado ? Pincel(Laranja) : Pincel(Colors.White, 0.6), 20, y + 20.8, 0, false);
        return Cartao(c, 300, y + 41.6, 22);
    }

    static Border DesenhaConsumo(Item[] itens)
    {
        Canvas c = new Canvas();
        TextBlock[] nome = new TextBlock[4], valor = new TextBlock[4];
        double soma = 0;
        for (int i = 0; i < 4; i++)
        {
            nome[i] = Bloco(itens[i].Nome, 11, FontWeights.SemiBold, Pincel(Colors.White, 0.6));
            valor[i] = Bloco(itens[i].Valor, 17, FontWeights.SemiBold, Pincel(itens[i].Cor));
            soma += nome[i].DesiredSize.Width + 4 + valor[i].DesiredSize.Width;
        }
        double x = 14, vao = (312 - soma) / 3;
        for (int i = 0; i < 4; i++)
        {
            Poe(c, nome[i], x, 27.2 - nome[i].BaselineOffset);
            x += nome[i].DesiredSize.Width + 4;
            Poe(c, valor[i], x, 27.2 - valor[i].BaselineOffset);
            x += valor[i].DesiredSize.Width + vao;
        }
        return Cartao(c, 340, 42, 12);
    }

    // ---- janelas ----

    // Arquivo de dados: so rele quando a data muda.
    sealed class Fonte
    {
        readonly string[] caminhos;
        string usado; DateTime quando;
        public string Texto; // null = nao existe
        public int Versao;
        public Fonte(params string[] c) { caminhos = c; }
        public void Le()
        {
            try
            {
                string a = null;
                foreach (string c in caminhos) if (File.Exists(c)) { a = c; break; }
                if (a == null) { if (Texto != null) { Texto = null; usado = null; Versao++; } return; }
                DateTime q = File.GetLastWriteTimeUtc(a);
                if (a == usado && q == quando) return;
                string t = new FileInfo(a).Length > 5 * 1024 * 1024 ? "" : File.ReadAllText(a);
                Texto = t; usado = a; quando = q; Versao++;
            }
            catch (Exception e) { Mac.Log("widget: " + e.Message); } // sendo gravado: tenta na proxima
        }
    }

    sealed class Widget : Window
    {
        readonly string arquivo;
        readonly int topo; // < 0: calendario (16,52); senao, canto direito nesse topo
        string chave;
        IntPtr h;
        public Action Clique;
        Point ponto; bool apertado;

        public Widget(string nome, int topo)
        {
            arquivo = System.IO.Path.Combine(Mac.Dados, nome + ".txt");
            this.topo = topo;
            Win.Enfeite(this);
            if (topo < 0) Cursor = Cursors.Hand;
            h = new WindowInteropHelper(this).EnsureHandle();
            // Arrasta so depois de andar: DragMove no aperto prende um toque rapido no modo de mover.
            MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { ponto = e.GetPosition(this); apertado = CaptureMouse(); };
            MouseMove += delegate(object o, MouseEventArgs e)
            {
                if (!apertado || (e.GetPosition(this) - ponto).Length < 4) return;
                apertado = false; ReleaseMouseCapture(); Arrasta();
            };
            MouseLeftButtonUp += delegate
            {
                if (!apertado) return;
                apertado = false; ReleaseMouseCapture();
                if (Clique != null) Clique();
            };
            Win.Mudou += Fundo;
            SystemEvents.DisplaySettingsChanged += delegate { Dispatcher.BeginInvoke((Action)Posiciona); };
        }

        // Fica atras de todas as janelas (nunca Topmost).
        // Win+D ergue a area de trabalho por cima de tudo: nesse caso, fica logo acima dela.
        void Fundo()
        {
            IntPtr f = Win.GetForegroundWindow(), acima = (IntPtr)1;
            string c = Win.Texto(f, true);
            if (c == "Progman" || c == "WorkerW")
            {
                acima = Vizinha(f, 3 /*a de cima*/);
                if (acima == h) return;
            }
            SetWindowPos(h, acima, 0, 0, 0, 0, 0x13);
        }

        // null = some. So redesenha quando a chave muda.
        public void Mostra(string nova, Func<Border> desenha)
        {
            if (nova == chave) return;
            chave = nova;
            if (nova == null) { Hide(); return; }
            Border b = desenha();
            Width = b.Width; Height = b.Height; Content = b;
            if (!IsVisible) { Show(); Posiciona(); }
            Fundo();
        }

        void Posiciona()
        {
            HwndSource s = HwndSource.FromHwnd(h);
            double escala = s == null ? 1 : s.CompositionTarget.TransformToDevice.M11;
            System.Drawing.Rectangle p = WinForms.Screen.PrimaryScreen.Bounds;
            System.Drawing.Point padrao = topo < 0 ? new System.Drawing.Point(p.Left + 16, p.Top + 52)
                : new System.Drawing.Point(p.Right - (int)Math.Ceiling(Width * escala) - 16, p.Top + topo);
            List<System.Drawing.Rectangle> telas = new List<System.Drawing.Rectangle>();
            foreach (WinForms.Screen t in WinForms.Screen.AllScreens) telas.Add(t.Bounds);
            string salvo = null;
            try { if (File.Exists(arquivo)) salvo = File.ReadAllText(arquivo); } catch { }
            System.Drawing.Point q = LerPos(salvo, telas.ToArray(), padrao);
            SetWindowPos(h, (IntPtr)1, q.X, q.Y, 0, 0, 0x11);
        }

        void Arrasta()
        {
            RECT a, b;
            GetWindowRect(h, out a);
            try { DragMove(); } catch (InvalidOperationException) { } // botao ja solto
            GetWindowRect(h, out b);
            if (b.L == a.L && b.T == a.T) return;
            try { File.WriteAllText(arquivo, string.Format(CultureInfo.InvariantCulture, "{0};{1}", b.L, b.T)); }
            catch (Exception e) { Mac.Log("posicao: " + e.Message); }
            Fundo();
        }
    }

    static void Repete(Action a, Func<TimeSpan> intervalo)
    {
        DispatcherTimer t = new DispatcherTimer { Interval = intervalo() };
        t.Tick += delegate
        {
            try { a(); } catch (Exception e) { Mac.Log("widget: " + e.Message); }
            t.Interval = intervalo();
        };
        t.Start();
        try { a(); } catch (Exception e) { Mac.Log("widget: " + e.Message); }
    }

    public static void Abrir()
    {
        string dados = System.IO.Path.Combine(Mac.Dados, "dados");

        if (Ajustes.Ligado("widget-calendario"))
        {
            Widget cal = new Widget("calendario", -1) { Clique = delegate { if (AoClicarCalendario != null) AoClicarCalendario(); } };
            Fonte fe = new Fonte(System.IO.Path.Combine(dados, "eventos.json"));
            List<Evento> eventos = null; int versao = -1;
            Repete(delegate
            {
                fe.Le();
                if (eventos == null || versao != fe.Versao) { versao = fe.Versao; eventos = LerEventos(fe.Texto); }
                DateTime n = DateTime.Now;
                cal.Mostra(n.ToString("yyyyMMddHHmm") + versao, delegate { return DesenhaCalendario(n, eventos); });
            }, delegate { return TimeSpan.FromMilliseconds(60000 - (DateTime.Now.Second * 1000 + DateTime.Now.Millisecond) + 20); });
        }

        if (Ajustes.Ligado("widget-limites"))
        {
            Widget lim = new Widget("limites", 116);
            Fonte fl = new Fonte(System.IO.Path.Combine(dados, "limites.json"));
            Repete(delegate
            {
                fl.Le();
                if (fl.Texto == null) { lim.Mostra(null, null); return; }
                Limites l = LerLimites(fl.Texto);
                DateTime n = DateTime.Now; double ms = AgoraMs();
                string chave = "" + fl.Versao;
                if (l != null)
                {
                    bool atrasado;
                    chave += Rodape(l.Atualizado, ms, out atrasado) + n.Date;
                    foreach (Faixa f in l.Faixas) { string r; chave += Resumo(f, n, out r) + r; }
                }
                lim.Mostra(chave, delegate { return DesenhaLimites(l, n, ms); });
            }, delegate { return TimeSpan.FromSeconds(fl.Texto != null && LerLimites(fl.Texto) == null ? 5 : 60); });
        }

        if (Ajustes.Ligado("widget-consumo"))
        {
            Widget con = new Widget("consumo", 52);
            Fonte fc = new Fonte(System.IO.Path.Combine(dados, "consumo.json"));
            Repete(delegate
            {
                fc.Le();
                if (fc.Texto == null) { con.Mostra(null, null); return; }
                Item[] itens = Consumo(fc.Texto, AgoraMs());
                string chave = "";
                foreach (Item i in itens) chave += i.Valor + i.Cor + ";";
                con.Mostra(chave, delegate { return DesenhaConsumo(itens); });
            }, delegate { return TimeSpan.FromSeconds(3); });
        }
    }

    // ---- testes e prova ----

    public static void Teste()
    {
        List<int> dez = Grade(2026, 12);
        Mac.Confere(dez.Count == 35 && dez[2] == 1 && dez[32] == 31 && dez[33] == 0, "dezembro 2026, domingo primeiro");
        Mac.Confere(Grade(2028, 2).Contains(29), "fevereiro 2028 bissexto");

        System.Drawing.Rectangle[] telas = { new System.Drawing.Rectangle(0, 0, 1920, 1080) };
        System.Drawing.Point pad = new System.Drawing.Point(16, 52);
        Mac.Confere(LerPos("1000;200", telas, pad) == new System.Drawing.Point(1000, 200), "posicao valida");
        bool volta = true;
        foreach (string s in new[] { null, "lixo", "1000", "1,5;2", "5000;200", "-500;20", "100;1079" }) volta &= LerPos(s, telas, pad) == pad;
        Mac.Confere(volta, "posicao invalida ou fora da tela volta ao padrao");

        List<Evento> ev = LerEventos("{\"eventos\":[{\"dia\":\"2026-12-30\",\"ini\":\"19:00\",\"fim\":\"20:00\",\"titulo\":\"b\"}," +
            "{\"dia\":\"2026-12-29\",\"ini\":\"22:00\",\"fim\":\"00:00\",\"fim_dia\":\"2026-12-31\",\"titulo\":\"varios\"}," +
            "{\"dia\":\"2026-12-30\",\"ini\":null,\"fim\":null,\"titulo\":\"inteiro\"}," +
            "{\"dia\":\"2026-12-30\",\"ini\":\"08:00\",\"fim\":\"09:00\",\"titulo\":\"passou\"},{\"dia\":\"x\"},5]}");
        DateTime agora = new DateTime(2026, 12, 30, 18, 42, 0);
        List<Evento> p = Proximos(ev, agora, 3);
        Mac.Confere(ev.Count == 4 && p.Count == 3 && p[0].Titulo == "varios" && p[1].Titulo == "inteiro" && p[2].Titulo == "b", "proximos eventos: varios dias, dia inteiro, passado fora");
        HashSet<DateTime> m = Marcados(ev);
        Mac.Confere(m.Count == 2 && m.Contains(agora.Date) && m.Contains(agora.Date.AddDays(-1)), "bolinhas: termino a meia-noite nao conta o dia");
        Mac.Confere(LerEventos("{lixo").Count == 0 && LerEventos(null).Count == 0 && LerEventos("[1]").Count == 0, "eventos.json invalido vira lista vazia");

        Limites l = LerLimites("{\"atualizado\":1000,\"janelas\":[{\"tipo\":\"session\",\"usado\":33.6,\"renova\":\"2026-12-30T22:00:00\"},{\"usado\":\"x\"}]}");
        string r;
        Mac.Confere(l != null && l.Faixas.Count == 1 && Resumo(l.Faixas[0], agora, out r) == 34 && r.EndsWith("22:00"), "limites: percentual e renovacao de hoje");
        Mac.Confere(Resumo(l.Faixas[0], agora.AddHours(5), out r) == 0, "limites: renovacao vencida zera");
        Mac.Confere(LerLimites("lixo") == null && LerLimites("{\"atualizado\":1,\"janelas\":[]}") == null, "limites.json invalido");
        bool atrasado;
        Rodape(0, 15 * 60000, out atrasado); bool antes = atrasado;
        Rodape(0, 15 * 60000 + 1, out atrasado);
        Mac.Confere(!antes && atrasado, "limites: atrasado depois de 15 min");

        Item[] c = Consumo("{\"atualizado\":1000,\"cpu\":75,\"gpu\":90,\"mem\":null,\"temp\":65.4}", 2000);
        Mac.Confere(c[0].Cor == Laranja && c[1].Cor == Vermelho && c[2].Valor == "\u2013" && c[3].Valor == "65\u00B0", "consumo: cores, ausente e arredondamento");
        Mac.Confere(Consumo("{\"atualizado\":1000,\"cpu\":5}", 31000)[0].Valor == "\u2013" && Consumo("lixo", 0)[0].Valor == "\u2013", "consumo velho ou invalido vira traco");
    }

    public static void Prova(string pasta)
    {
        DateTime n = new DateTime(2026, 12, 30, 18, 42, 0);
        List<Evento> ev = new List<Evento>();
        foreach (int d in new[] { 24, 25, 26, 27, 28, 29, 31 }) ev.Add(new Evento { Ini = new DateTime(2026, 12, d, 9, 0, 0), Fim = new DateTime(2026, 12, d, 10, 0, 0), Titulo = "Aula" });
        string[] titulos = { "Caminhada", "Reuni\u00E3o de equipe", "Jantar com amigos" };
        int[] ini = { 17 * 60 + 30, 19 * 60, 20 * 60 + 30 };
        for (int i = 0; i < 3; i++) ev.Add(new Evento { Ini = n.Date.AddMinutes(ini[i]), Fim = n.Date.AddMinutes(ini[i] + (i == 1 ? 90 : 75)), Titulo = titulos[i] });
        ev.Sort(delegate(Evento a, Evento b) { return a.Ini.CompareTo(b.Ini); });
        Foto(DesenhaCalendario(n, ev), pasta, "calendario.png");

        Limites l = new Limites { Atualizado = 0 };
        l.Faixas.Add(new Faixa { Tipo = "session", Usado = 34, Renova = "2026-12-30T22:00:00" });
        l.Faixas.Add(new Faixa { Tipo = "weekly_all", Usado = 7, Renova = "2027-01-05T06:00:00" });
        Foto(DesenhaLimites(l, n, 60000), pasta, "limites.png");

        Foto(DesenhaConsumo(Consumo("{\"atualizado\":0,\"cpu\":12,\"gpu\":13,\"mem\":48,\"temp\":65}", 0)), pasta, "consumo.png");
    }

    static void Foto(Border cartao, string pasta, string nome)
    {
        Mac.Grava(new Border { Background = Brushes.Black, Child = cartao }, System.IO.Path.Combine(pasta, nome), 1.25);
    }
}
