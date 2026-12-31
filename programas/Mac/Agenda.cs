using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;

// Agenda em mes, semana e dia. Le o eventos.json gravado por programas/Dados/sincronizar.py.
public static class Agenda
{
    const double W = 860, H = 600;
    const int MaxPilulas = 3; // com mais que isso, a ultima vaga vira o "+n"
    static readonly bool Pt = CultureInfo.CurrentUICulture.Name.StartsWith("pt", StringComparison.OrdinalIgnoreCase);
    static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo(Pt ? "pt-BR" : "en-US");
    static readonly string Arquivo = Path.Combine(Mac.Dados, @"dados\eventos.json"), Preferencias = Path.Combine(Mac.Dados, "agenda.txt");
    static string T(string pt, string en) { return Pt ? pt : en; }

    sealed class Cal { public string Id, Nome; public Color Cor; }
    sealed class Evento { public string Agenda = "", Titulo = "", Local = "", Dia = "", Ini, Fim; }
    sealed class Dados
    {
        public List<Cal> Cals = new List<Cal>();
        public Dictionary<string, List<Evento>> PorDia = new Dictionary<string, List<Evento>>();
    }

    static Dados dados = new Dados();
    static bool temArquivo;
    static readonly HashSet<string> ocultas = new HashSet<string>();
    static string vista = "mes"; // mes, semana, dia
    static DateTime sel = DateTime.Today;
    static Window janela;
    static Border raiz;
    static Canvas camada; // onde o balao aparece
    static Border balao;
    static DateTime fechada;

    // ---- funcoes puras ----
    static string Iso(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
    static string Horario(Evento e) { return e.Ini != null ? e.Ini + " \u2013 " + e.Fim : T("Dia inteiro", "All day"); }

    static string Campo(IDictionary<string, object> d, string k)
    {
        object v;
        return d.TryGetValue(k, out v) ? v as string : null;
    }

    static IEnumerable<IDictionary<string, object>> Lista(IDictionary<string, object> d, string k)
    {
        object v;
        System.Collections.IEnumerable l = d.TryGetValue(k, out v) ? v as System.Collections.IEnumerable : null;
        if (l != null)
            foreach (object o in l)
                if (o is IDictionary<string, object>) yield return (IDictionary<string, object>)o;
    }

    // Arquivo de fora: cor validada, campos ausentes viram vazio, evento sem data e ignorado.
    static Dados Le(string json)
    {
        Dados r = new Dados();
        IDictionary<string, object> raizJson = new JavaScriptSerializer { MaxJsonLength = 20 * 1024 * 1024 }.DeserializeObject(json) as IDictionary<string, object>;
        if (raizJson == null) throw new FormatException("eventos.json sem objeto");
        foreach (IDictionary<string, object> a in Lista(raizJson, "agendas"))
        {
            string cor = Campo(a, "cor") ?? "";
            r.Cals.Add(new Cal { Id = Campo(a, "id") ?? "", Nome = Campo(a, "nome") ?? "", Cor = Central.Cor(Regex.IsMatch(cor, "^#[0-9a-fA-F]{6}$") ? cor : "#0A84FF") });
        }
        foreach (IDictionary<string, object> x in Lista(raizJson, "eventos"))
        {
            Evento e = new Evento
            {
                Agenda = Campo(x, "agenda") ?? "", Titulo = Campo(x, "titulo") ?? "", Local = Campo(x, "local") ?? "",
                Dia = Campo(x, "dia") ?? "", Ini = Campo(x, "ini"), Fim = Campo(x, "fim")
            };
            if (e.Dia.Length != 10) continue;
            DateTime d, ult;
            string fimDia = Campo(x, "fim_dia");
            if (e.Ini == null || fimDia == null || !Data(e.Dia, out d) || !Data(fimDia, out ult) || ult <= d) { Guarda(r, e); continue; }
            // varios dias: do inicio ate o fim do dia, dias inteiros no meio, e o resto no ultimo
            for (DateTime k = d; k <= ult && (k - d).Days < 62; k = k.AddDays(1))
                if (k < ult || e.Fim != "00:00")
                    Guarda(r, new Evento { Agenda = e.Agenda, Titulo = e.Titulo, Local = e.Local, Dia = Iso(k),
                        Ini = k == d ? e.Ini : k < ult ? null : "00:00", Fim = k == ult ? e.Fim : k == d ? "23:59" : null });
        }
        foreach (List<Evento> l in r.PorDia.Values) // dia inteiro primeiro, depois por hora e titulo
            l.Sort(delegate(Evento a, Evento b) { int c = string.CompareOrdinal(a.Ini ?? "", b.Ini ?? ""); return c != 0 ? c : string.Compare(a.Titulo, b.Titulo, StringComparison.CurrentCulture); });
        return r;
    }

    static bool Data(string s, out DateTime d) { return DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d); }

    static void Guarda(Dados r, Evento e)
    {
        List<Evento> l;
        if (!r.PorDia.TryGetValue(e.Dia, out l)) r.PorDia[e.Dia] = l = new List<Evento>();
        l.Add(e);
    }

    static List<Evento> Do(DateTime d)
    {
        List<Evento> l;
        return dados.PorDia.TryGetValue(Iso(d), out l) ? l.FindAll(delegate(Evento e) { return !ocultas.Contains(e.Agenda); }) : new List<Evento>();
    }

    static DateTime Move(DateTime d, string v, int n) { return v == "mes" ? d.AddMonths(n) : d.AddDays(v == "semana" ? 7 * n : n); }

    static int Semanas(int[] grade) { return grade.Length / 7; }

    // Abaixo do alvo; se nao couber, acima. Nunca sai do painel.
    static Point LugarBalao(Rect alvo, double altura)
    {
        double x = Math.Min(Math.Max(alvo.Left, 8), W - 268);
        double y = alvo.Bottom + 6 + altura > H ? alvo.Top - altura - 6 : alvo.Bottom + 6;
        return new Point(x, Math.Max(8, y));
    }

    static Cal CalDe(string id) { return dados.Cals.Find(delegate(Cal c) { return c.Id == id; }); }
    static Color CorDe(string id) { Cal c = CalDe(id); return c != null ? c.Cor : Central.Cor("#0A84FF"); }

    // ---- arquivos ----
    static void Carrega()
    {
        dados = new Dados(); temArquivo = false;
        try { if (File.Exists(Arquivo)) { dados = Le(File.ReadAllText(Arquivo)); temArquivo = true; } }
        catch (Exception e) { Mac.Log("agenda: " + e.Message); }
        ocultas.Clear();
        try
        {
            if (!File.Exists(Preferencias)) return;
            string[] l = File.ReadAllLines(Preferencias);
            if (l.Length > 0 && (l[0] == "mes" || l[0] == "semana" || l[0] == "dia")) vista = l[0];
            for (int i = 1; i < l.Length; i++) ocultas.Add(l[i]);
        }
        catch (Exception e) { Mac.Log("agenda, preferencias: " + e.Message); }
    }

    static void Salva()
    {
        try
        {
            List<string> l = new List<string> { vista }; l.AddRange(ocultas);
            File.WriteAllLines(Preferencias, l.ToArray());
        }
        catch (Exception e) { Mac.Log("agenda, preferencias: " + e.Message); }
    }

    // ---- janela ----
    public static void Alterna()
    {
        if (janela != null) { Fecha(); return; }
        if ((DateTime.Now - fechada).TotalMilliseconds < 300) return; // o mesmo clique que tirou o foco
        Carrega(); sel = DateTime.Today;
        raiz = Central.Moldura();
        Window w = new Window
        {
            Width = W, Height = H, Topmost = true, Content = raiz, Title = "Agenda",
            Left = (SystemParameters.PrimaryScreenWidth - W) / 2, Top = (SystemParameters.PrimaryScreenHeight - H) / 2
        };
        Central.Vidro(w, raiz, 12, Color.FromArgb(184, 246, 248, 252));
        w.PreviewKeyDown += Teclado;
        w.Deactivated += delegate { Fecha(); };
        w.Closed += delegate { janela = null; fechada = DateTime.Now; };
        janela = w;
        Desenha(false);
        w.Show(); w.Activate(); Win.Traz(new WindowInteropHelper(w).Handle);
    }

    static void Fecha()
    {
        Window w = janela;
        if (w == null) return;
        janela = null;
        try { w.Close(); } catch (InvalidOperationException) { } // ja esta fechando
    }

    static void Teclado(object s, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { if (balao != null) FechaBalao(); else Fecha(); e.Handled = true; return; }
        int passo = e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 : e.Key == Key.Up ? -7 : e.Key == Key.Down ? 7 : 0;
        if (passo != 0) sel = sel.AddDays(passo);
        else if (e.Key == Key.PageUp || e.Key == Key.PageDown) sel = Move(sel, vista, e.Key == Key.PageUp ? -1 : 1);
        else if (e.Key == Key.Home) sel = DateTime.Today;
        else return;
        e.Handled = true;
        Desenha(true);
    }

    static void Vai(DateTime d) { sel = d; Desenha(false); }

    static void Desenha(bool focar)
    {
        balao = null;
        Button foco = null;
        FrameworkElement corpo = vista == "semana" ? VistaSemana(out foco) : vista == "dia" ? VistaDia() : VistaMes(out foco);
        corpo.Margin = new Thickness(14, 0, 14, 14);
        DockPanel principal = new DockPanel();
        FrameworkElement cab = Cabecalho();
        DockPanel.SetDock(cab, System.Windows.Controls.Dock.Top);
        principal.Children.Add(cab); principal.Children.Add(corpo);
        DockPanel tudo = new DockPanel();
        FrameworkElement lat = Lateral();
        DockPanel.SetDock(lat, System.Windows.Controls.Dock.Left);
        tudo.Children.Add(lat); tudo.Children.Add(principal);
        camada = new Canvas();
        Grid g = new Grid { Width = W - 2, Height = H - 2 };
        g.Children.Add(tudo); g.Children.Add(camada);
        g.PreviewMouseLeftButtonDown += delegate { if (balao != null && !balao.IsMouseOver) FechaBalao(); };
        raiz.Child = new Border { BorderBrush = Central.Preto(0.12), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Child = g };
        if (focar && foco != null) { raiz.UpdateLayout(); foco.Focus(); }
    }

    static FrameworkElement Cabecalho()
    {
        string mes = sel.ToString("MMMM", Cultura);
        StackPanel tit = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        TextBlock m = Central.Txt(char.ToUpper(mes[0], Cultura) + mes.Substring(1), 26, FontWeights.Bold);
        TextBlock a = Central.Txt(sel.Year.ToString(CultureInfo.InvariantCulture), 20, FontWeights.SemiBold);
        a.Foreground = Central.Pincel(Central.Cor("#ff3b30")); a.Margin = new Thickness(8, 0, 0, 1.5); a.VerticalAlignment = VerticalAlignment.Bottom;
        tit.Children.Add(m); tit.Children.Add(a);

        Border nav = Grupo(8, 0.05,
            Texto("\u2039", 13, FontWeights.Normal, 6, new Thickness(10, 4, 10, 4), delegate { Vai(Move(sel, vista, -1)); }, T("Anterior", "Previous")),
            Texto(T("Hoje", "Today"), 13, FontWeights.Normal, 6, new Thickness(10, 4, 10, 4), delegate { Vai(DateTime.Today); }, null),
            Texto("\u203A", 13, FontWeights.Normal, 6, new Thickness(10, 4, 10, 4), delegate { Vai(Move(sel, vista, 1)); }, T("Pr\u00F3ximo", "Next")));

        List<UIElement> seg = new List<UIElement>();
        foreach (string[] v in new[] { new[] { "dia", T("Dia", "Day") }, new[] { "semana", T("Semana", "Week") }, new[] { "mes", T("M\u00EAs", "Month") } })
        {
            string id = v[0];
            Button b = Texto(v[1], 12, FontWeights.Medium, 5, new Thickness(11, 4, 11, 4), delegate { vista = id; Salva(); Desenha(false); }, null);
            if (id != vista) { seg.Add(b); continue; }
            b.Background = Brushes.White;
            b.Effect = new DropShadowEffect { BlurRadius = 2, ShadowDepth = 1, Direction = 270, Opacity = 0.15 };
            seg.Add(b);
        }
        Border s = Grupo(7, 0.06, seg.ToArray()); s.Margin = new Thickness(20, 0, 0, 0); nav.Margin = new Thickness(12, 0, 0, 0);

        DockPanel d = new DockPanel { Margin = new Thickness(18, 14, 18, 10) };
        DockPanel.SetDock(s, System.Windows.Controls.Dock.Right); DockPanel.SetDock(nav, System.Windows.Controls.Dock.Right);
        d.Children.Add(s); d.Children.Add(nav); d.Children.Add(tit);
        return d;
    }

    static Border Grupo(double raio, double fundo, params UIElement[] filhos)
    {
        StackPanel p = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (UIElement f in filhos) p.Children.Add(f);
        return new Border { Background = Central.Preto(fundo), CornerRadius = new CornerRadius(raio), Padding = new Thickness(2), VerticalAlignment = VerticalAlignment.Center, Child = p };
    }

    static Button Texto(string s, double tam, FontWeight peso, double raio, Thickness padding, Action clique, string nome)
    {
        Button b = Central.Botao(Central.Txt(s, tam, peso), raio, null, clique, nome ?? s);
        b.Padding = padding;
        return b;
    }

    static FrameworkElement Lateral()
    {
        DockPanel d = new DockPanel { LastChildFill = false };
        TextBlock cab = Central.Txt(T("AGENDAS", "CALENDARS"), 11, FontWeights.SemiBold);
        cab.Foreground = Cinza; cab.Margin = new Thickness(8, 4, 8, 8);
        Poe(d, cab);
        if (dados.Cals.Count == 0)
        {
            TextBlock v = Central.Txt(temArquivo ? T("Nenhuma agenda sincronizada.", "No calendar synced.") : T("Sem eventos.json. Rode a sincroniza\u00E7\u00E3o da agenda.", "No eventos.json. Run the calendar sync."), 12, FontWeights.Normal);
            v.TextWrapping = TextWrapping.Wrap; v.Foreground = Cinza; v.Margin = new Thickness(8, 0, 8, 0);
            Poe(d, v);
        }
        foreach (Cal c in dados.Cals)
        {
            string id = c.Id;
            StackPanel p = new StackPanel { Orientation = Orientation.Horizontal };
            CheckBox cx = new CheckBox { IsChecked = !ocultas.Contains(id), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, Focusable = false };
            p.Children.Add(cx);
            p.Children.Add(new System.Windows.Shapes.Ellipse { Width = 10, Height = 10, Fill = Central.Pincel(c.Cor), Margin = new Thickness(8, 0, 8, 0) });
            TextBlock n = Central.Txt(c.Nome, 13, FontWeights.Normal); n.MaxWidth = 122;
            p.Children.Add(n);
            Button b = Central.Botao(p, 6, null, delegate { if (!ocultas.Remove(id)) ocultas.Add(id); Salva(); Desenha(false); }, T("Mostrar ", "Show ") + c.Nome);
            b.Padding = new Thickness(8, 6, 8, 6); b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 4, 0, 0);
            Poe(d, b);
        }
        Button g = Texto(T("Abrir no Google Agenda", "Open Google Calendar"), 12, FontWeights.Medium, 8, new Thickness(8), delegate { Mac.Abre("https://calendar.google.com"); }, null);
        g.Background = Central.Preto(0.05); g.Foreground = Central.Azul;
        DockPanel.SetDock(g, System.Windows.Controls.Dock.Bottom); d.Children.Add(g);
        return new Border { Width = 196, Padding = new Thickness(12, 16, 12, 16), BorderBrush = Central.Preto(0.08), BorderThickness = new Thickness(0, 0, 1, 0), Child = d };
    }

    static void Poe(DockPanel d, UIElement e) { DockPanel.SetDock(e, System.Windows.Controls.Dock.Top); d.Children.Add(e); }

    static readonly SolidColorBrush Cinza = Central.Pincel(Central.Cor("#8e8e93")), Vermelho = Central.Pincel(Central.Cor("#ff3b30"));

    static Border Numero(DateTime d)
    {
        bool hoje = d == DateTime.Today;
        TextBlock t = Central.Txt(d.Day.ToString(CultureInfo.InvariantCulture), 13, hoje ? FontWeights.SemiBold : FontWeights.Medium);
        t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center;
        if (hoje) t.Foreground = Brushes.White;
        return new Border
        {
            Width = 22, Height = 22, CornerRadius = new CornerRadius(11), HorizontalAlignment = HorizontalAlignment.Center,
            Background = hoje ? Vermelho : null, BorderBrush = !hoje && d == sel ? Vermelho : null, BorderThickness = new Thickness(!hoje && d == sel ? 1.5 : 0), Child = t
        };
    }

    static Button Pilula(Evento ev)
    {
        TextBlock t = Central.Txt("", 11, FontWeights.Normal);
        t.LineHeight = 16; t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; t.Foreground = Brushes.White;
        if (ev.Ini != null) t.Inlines.Add(new System.Windows.Documents.Run(ev.Ini + "  ") { FontWeight = FontWeights.SemiBold });
        t.Inlines.Add(ev.Titulo);
        Button b = null;
        b = Central.Botao(t, 4, Central.Pincel(CorDe(ev.Agenda)), delegate { AbreBalao(ev, b); }, ev.Titulo + ", " + Horario(ev));
        b.Padding = new Thickness(6, 1, 6, 1); b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Margin = new Thickness(0, 2, 0, 0);
        return b;
    }

    // Celula clicavel (mes e semana): seleciona o dia.
    static Button Celula(DateTime d, UIElement filho, Thickness padding)
    {
        Button b = Central.Botao(filho, 0, null, delegate { Vai(d); }, d.ToString("D", Cultura) + ", " + Do(d).Count + T(" evento(s)", " event(s)"));
        b.BorderBrush = Central.Preto(0.06); b.Padding = padding; b.ClipToBounds = true;
        b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.VerticalContentAlignment = VerticalAlignment.Top;
        return b;
    }

    static string Curto(int diaSemana) { return (Pt ? new[] { "Dom", "Seg", "Ter", "Qua", "Qui", "Sex", "S\u00E1b" } : new[] { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" })[diaSemana]; }

    static FrameworkElement VistaMes(out Button foco)
    {
        foco = null;
        int[] g = Widgets.Grade(sel.Year, sel.Month).ToArray();
        int linhas = Semanas(g);
        UniformGrid cabs = new UniformGrid { Columns = 7 };
        for (int i = 0; i < 7; i++)
        {
            TextBlock t = Central.Txt(Curto(i), 11, FontWeights.SemiBold);
            t.Foreground = Cinza; t.TextAlignment = TextAlignment.Center; t.Margin = new Thickness(0, 6, 0, 6);
            cabs.Children.Add(t);
        }
        UniformGrid grade = new UniformGrid { Columns = 7, Rows = linhas };
        for (int i = 0; i < linhas * 7; i++)
        {
            if (g[i] == 0)
            {
                grade.Children.Add(new Border { Background = Central.Preto(0.015), BorderBrush = Central.Preto(0.06), BorderThickness = new Thickness(0, 0, 1, 1) });
                continue;
            }
            DateTime d = new DateTime(sel.Year, sel.Month, g[i]);
            StackPanel p = new StackPanel();
            p.Children.Add(Numero(d));
            List<Evento> l = Do(d);
            int cabem = l.Count > MaxPilulas ? MaxPilulas - 1 : l.Count;
            for (int k = 0; k < cabem; k++) p.Children.Add(Pilula(l[k]));
            if (l.Count > cabem)
            {
                TextBlock mais = Central.Txt("+" + (l.Count - cabem), 11, FontWeights.Medium);
                mais.Foreground = Cinza; mais.Margin = new Thickness(4, 2, 0, 0);
                p.Children.Add(mais);
            }
            Button c = Celula(d, p, new Thickness(5, 4, 5, 4));
            c.BorderThickness = new Thickness(0, 0, 1, 1);
            if (d == sel) foco = c;
            grade.Children.Add(c);
        }
        DockPanel dp = new DockPanel();
        DockPanel.SetDock(cabs, System.Windows.Controls.Dock.Top);
        dp.Children.Add(cabs);
        dp.Children.Add(new Border { BorderBrush = Central.Preto(0.06), BorderThickness = new Thickness(1, 0, 0, 0), Child = grade });
        return new Border { BorderBrush = Central.Preto(0.08), BorderThickness = new Thickness(0, 1, 0, 0), Child = dp };
    }

    static FrameworkElement VistaSemana(out Button foco)
    {
        foco = null;
        DateTime ini = sel.AddDays(-(int)sel.DayOfWeek);
        UniformGrid s = new UniformGrid { Columns = 7, Rows = 1 };
        for (int i = 0; i < 7; i++)
        {
            DateTime d = ini.AddDays(i);
            StackPanel p = new StackPanel();
            TextBlock t = Central.Txt(Curto(i).ToUpper(Cultura), 11, FontWeights.SemiBold);
            t.Foreground = Cinza; t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 0, 0, 2);
            p.Children.Add(t);
            Border n = Numero(d); n.BorderThickness = new Thickness(0); n.Margin = new Thickness(0, 0, 0, 8);
            p.Children.Add(n);
            foreach (Evento ev in Do(d)) p.Children.Add(Pilula(ev));
            Button c = Celula(d, p, new Thickness(5, 6, 5, 6));
            c.BorderThickness = new Thickness(0, 0, 1, 0);
            if (d == sel) foco = c;
            s.Children.Add(c);
        }
        return new Border { BorderBrush = Central.Preto(0.08), BorderThickness = new Thickness(0, 1, 0, 0), Child = s };
    }

    static FrameworkElement VistaDia()
    {
        StackPanel p = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        List<Evento> l = Do(sel);
        if (l.Count == 0)
        {
            TextBlock v = Central.Txt(T("Nenhum evento neste dia.", "No events on this day."), 13, FontWeights.Normal);
            v.Foreground = Cinza; v.TextAlignment = TextAlignment.Center; v.Margin = new Thickness(0, 24, 0, 24);
            p.Children.Add(v);
        }
        foreach (Evento ev in l)
        {
            Evento x = ev;
            DockPanel d = new DockPanel();
            TextBlock h = Central.Txt(x.Ini ?? T("dia inteiro", "all day"), 12, FontWeights.Normal);
            h.Foreground = Cinza; h.Width = 62; h.Margin = new Thickness(0, 1, 12, 0); h.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(h, System.Windows.Controls.Dock.Left); d.Children.Add(h);
            StackPanel tit = new StackPanel();
            tit.Children.Add(Central.Txt(x.Titulo, 13, FontWeights.Bold));
            if (x.Local != "") { TextBlock loc = Central.Txt(x.Local, 12, FontWeights.Normal); loc.Foreground = Cinza; tit.Children.Add(loc); }
            d.Children.Add(tit);
            Border linha = new Border { BorderBrush = Central.Pincel(CorDe(x.Agenda)), BorderThickness = new Thickness(4, 0, 0, 0), CornerRadius = new CornerRadius(8), Background = Central.Preto(0.035), Padding = new Thickness(10, 8, 10, 8), Child = d };
            Button b = null;
            b = Central.Botao(linha, 8, null, delegate { AbreBalao(x, b); }, x.Titulo + ", " + Horario(x));
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Margin = new Thickness(0, 0, 0, 6);
            p.Children.Add(b);
        }
        return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = p };
    }

    static void FechaBalao() { camada.Children.Clear(); balao = null; }

    static void AbreBalao(Evento ev, FrameworkElement alvo)
    {
        FechaBalao();
        StackPanel p = new StackPanel();
        string dia = ev.Dia.Substring(8) + "/" + ev.Dia.Substring(5, 2);
        foreach (TextBlock t in new[] { Central.Txt(ev.Titulo, 14, FontWeights.SemiBold), Central.Txt(Horario(ev) + " \u00B7 " + dia, 12, FontWeights.Normal, 0.8), ev.Local == "" ? null : Central.Txt(ev.Local, 12, FontWeights.Normal, 0.8) })
        {
            if (t == null) continue;
            t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 0, 0, 4);
            p.Children.Add(t);
        }
        Cal c = CalDe(ev.Agenda);
        TextBlock n = Central.Txt("\u25CF " + (c != null ? c.Nome : ""), 11, FontWeights.SemiBold);
        n.Foreground = Central.Pincel(CorDe(ev.Agenda)); n.Margin = new Thickness(0, 4, 0, 0);
        p.Children.Add(n);
        balao = new Border
        {
            Width = 260, Background = Brushes.White, CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 10, 12, 10), Child = p,
            BorderBrush = Central.Preto(0.12), BorderThickness = new Thickness(0.5),
            Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 8, Direction = 270, Opacity = 0.22 }
        };
        balao.Measure(new Size(260, H));
        Rect r = alvo.TransformToVisual(camada).TransformBounds(new Rect(alvo.RenderSize));
        Point q = LugarBalao(r, balao.DesiredSize.Height);
        Canvas.SetLeft(balao, q.X); Canvas.SetTop(balao, q.Y);
        camada.Children.Add(balao);
    }

    // ---- testes e prova ----
    public static void Teste()
    {
        Dados d = Le("{\"agendas\":[{\"id\":\"a\",\"nome\":\"A\",\"cor\":\"#112233\"},{\"id\":\"b\",\"nome\":\"B\",\"cor\":\"vermelho\"}],"
            + "\"eventos\":[{\"agenda\":\"a\",\"titulo\":\"tarde\",\"dia\":\"2026-12-30\",\"ini\":\"15:00\",\"fim\":\"16:00\"},"
            + "{\"agenda\":\"a\",\"titulo\":\"cedo\",\"dia\":\"2026-12-30\",\"ini\":\"08:00\",\"fim\":\"09:00\"},"
            + "{\"agenda\":\"b\",\"titulo\":\"feriado\",\"dia\":\"2026-12-30\",\"ini\":null,\"fim\":null},{\"titulo\":\"sem dia\"}]}");
        List<Evento> l = d.PorDia["2026-12-30"];
        Mac.Confere(d.PorDia.Count == 1 && l.Count == 3 && l[0].Titulo == "feriado" && l[1].Titulo == "cedo" && l[2].Titulo == "tarde", "agenda: le o json e ordena o dia");
        Mac.Confere(d.Cals[0].Cor == Central.Cor("#112233") && d.Cals[1].Cor == Central.Cor("#0A84FF"), "agenda: cor invalida vira azul");
        Dados v = Le("{\"eventos\":[{\"dia\":\"2026-12-29\",\"ini\":\"22:00\",\"fim\":\"00:00\",\"fim_dia\":\"2026-12-31\",\"titulo\":\"v\"}]}");
        Mac.Confere(v.PorDia.Count == 2 && v.PorDia["2026-12-29"][0].Fim == "23:59" && v.PorDia["2026-12-30"][0].Ini == null, "agenda: evento de varios dias");
        DateTime jan31 = new DateTime(2026, 1, 31);
        Mac.Confere(Move(jan31, "mes", 1) == new DateTime(2026, 2, 28) && Move(jan31, "semana", -1) == new DateTime(2026, 1, 24) && Move(jan31, "dia", 1) == new DateTime(2026, 2, 1), "agenda: anterior e proximo");
        Mac.Confere(Semanas(Widgets.Grade(2026, 2).ToArray()) == 4 && Semanas(Widgets.Grade(2026, 12).ToArray()) == 5 && Semanas(Widgets.Grade(2026, 8).ToArray()) == 6, "agenda: semanas do mes");
        Point p = LugarBalao(new Rect(800, 560, 50, 16), 100);
        Mac.Confere(p.X == W - 268 && p.Y == 454, "agenda: balao nao sai do painel");
    }

    public static void Prova(string pasta)
    {
        dados = new Dados(); ocultas.Clear(); temArquivo = true; vista = "mes"; sel = DateTime.Today;
        string[] cores = { "#0A84FF", "#30A14E", "#BF5AF2" }, nomes = { "Pessoal", "Trabalho", "Estudos" };
        for (int i = 0; i < 3; i++) dados.Cals.Add(new Cal { Id = nomes[i], Nome = nomes[i], Cor = Central.Cor(cores[i]) });
        string[] titulos = { "Reuni\u00E3o de exemplo", "Almo\u00E7o", "Aula ficticia", "Entrega", "Treino" };
        for (int k = 0; k < 16; k++)
        {
            DateTime d = new DateTime(sel.Year, sel.Month, 1 + k * 5 % 27);
            if (k >= 12) d = sel;
            List<Evento> l;
            if (!dados.PorDia.TryGetValue(Iso(d), out l)) dados.PorDia[Iso(d)] = l = new List<Evento>();
            l.Add(new Evento { Agenda = nomes[k % 3], Titulo = titulos[k % 5], Dia = Iso(d), Ini = k % 4 == 0 ? null : (8 + k % 9).ToString("00") + ":00", Fim = (9 + k % 9).ToString("00") + ":00" });
        }
        raiz = Central.Moldura(); raiz.CornerRadius = new CornerRadius(12);
        raiz.Background = Central.Pincel(Color.FromArgb(225, 246, 248, 252));
        Desenha(false);
        Central.SobreFundo(raiz, Path.Combine(pasta, "agenda.png"));
    }
}
