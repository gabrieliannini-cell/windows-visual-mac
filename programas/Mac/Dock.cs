using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using Forma = System.Windows.Shapes;

// Dock no estilo do Mac. Fixados vem de %LOCALAPPDATA%\VisualMac\dock.txt.
static class Dock
{
    const string AppsFolder = "shell:AppsFolder\\", Explorer = @"C:\Windows\explorer.exe";
    static readonly bool PT = CultureInfo.CurrentUICulture.Name.StartsWith("pt", StringComparison.OrdinalIgnoreCase);
    static readonly string Arquivo = Path.Combine(Mac.Dados, "dock.txt");
    static readonly Dictionary<string, ImageSource> icones = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, string> nomes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, Fixo> fixosCache = new Dictionary<string, Fixo>(StringComparer.OrdinalIgnoreCase);
    const double ALTURA = 128;
    static Window janela;
    static DispatcherTimer espreita;
    static Tela tela;
    static string assinatura;
    static bool revelado;
    static readonly List<string> vistos = new List<string>(); // ordem em que os programas abriram: o dock nao embaralha ao trocar de janela

    sealed class Fixo { public string Alvo = "", Aumid = "", Exe = ""; }

    sealed class Item
    {
        public int Tipo; // 0 iniciar, 1 programa, 2 separador, 3 lixeira
        public string Chave = "", Alvo = "", Rotulo = "", Aumid = "", Exe = "";
        public Fixo Fixo; public ImageSource Icone; public List<Janela> Js = new List<Janela>();
    }

    sealed class Tela
    {
        public StackPanel Raiz; public Border Rotulo; public TextBlock Nome;
        public List<Item> Itens; public List<FrameworkElement> Slots = new List<FrameworkElement>(); public List<ScaleTransform> Escalas = new List<ScaleTransform>();
    }

    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);

    public static void Abrir()
    {
        janela = new Window { Topmost = true, Height = ALTURA };
        Win.Enfeite(janela);
        janela.Background = null; // sem fundo: a area vazia deixa o clique passar
        Posiciona(); // antes de mostrar: a janela tem tamanho fixo e nunca anda, so o desenho no meio muda
        janela.Show();
        janela.MouseLeave += delegate { if (revelado && Win.Coberta(janela)) { revelado = false; Esconde(); } };
        espreita = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        espreita.Tick += delegate { if (NaBorda()) { revelado = true; Mostra(); } };
        DispatcherTimer rel = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        rel.Tick += delegate { Atualiza(); };
        rel.Start();
        Win.Mudou += Atualiza;
        SystemEvents.DisplaySettingsChanged += delegate { janela.Dispatcher.BeginInvoke((Action)Posiciona); };
        Atualiza();
    }

    public static void Teste()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "dock-teste-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try
        {
            List<Fixo> fx = new List<Fixo> { new Fixo { Alvo = "shell:AppsFolder\\Foo.App!Main", Aumid = "Foo.App!Main" } };
            Mac.Confere(Casa("foo.app!main", "", fx) == 0, "AUMID igual, caixa diferente");
            fx = new List<Fixo> { new Fixo { Alvo = @"C:\Apps\Tool.exe", Exe = @"C:\Apps\Tool.exe" } };
            Mac.Confere(Casa("", @"c:\apps\TOOL.EXE", fx) == 0, "exe com caixa diferente");
            string lnk = Path.Combine(tmp, "Bloco.lnk");
            CriaLnk(lnk, @"C:\Windows\notepad.exe");
            fx = new List<Fixo> { FixoDe(lnk) };
            Mac.Confere(Casa("", @"C:\WINDOWS\notepad.exe", fx) == 0, "atalho e exe iguais");
            Mac.Confere(Casa("", @"C:\Windows\write.exe", fx) == -1, "exe diferente nao casa com atalho");
            string chrome = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
            fx = new List<Fixo> { new Fixo { Alvo = chrome, Exe = chrome } };
            Mac.Confere(Casa("Chrome.Aumid", chrome, fx) == 0, "Chrome com AUMID casa pelo exe");
            Mac.Confere(Casa("", @"C:\a\x.exe", new List<Fixo> { new Fixo { Exe = @"C:\b\x.exe" } }) == -1 && Casa("", "", fx) == -1, "exes diferentes nao casam");
            Mac.Confere(ChaveJanela("Abc", "x.exe") == ChaveJanela("ABC", "") && ChaveJanela("", @"C:\X.exe") == @"c:\x.exe", "chave: AUMID antes do exe, minusculas");
            Mac.Confere(FixoDe(AppsFolder + "A!B").Aumid == "A!B", "fixado por AUMID");
            List<Janela> js = new List<Janela> { new Janela { Exe = @"C:\a\x.exe", Titulo = "1" }, new Janela { Exe = @"c:\A\X.EXE", Titulo = "2" }, new Janela { Exe = @"C:\b\y.exe", Titulo = "3" } };
            List<Item> m = Monta(new List<Fixo>(), js);
            Mac.Confere(m.Count == 2 && m[0].Js.Count == 2, "janelas do mesmo exe ficam no mesmo grupo");

            js.Reverse();
            Mac.Confere(Monta(new List<Fixo>(), js)[0].Chave == m[0].Chave, "trocar o foco nao muda a ordem");

            Tela td = Desenha(new List<Item> { new Item { Tipo = 0 }, new Item { Tipo = 1, Rotulo = new string('W', 80) } });
            Layout(td.Raiz); Size s0 = td.Raiz.DesiredSize;
            Aplica(td, 1, false); Layout(td.Raiz);
            Mac.Confere(td.Raiz.DesiredSize == s0 && s0.Height <= ALTURA, "nome longo sob o mouse nao mexe no dock");

            string arq = Path.Combine(tmp, "dock.txt");
            File.WriteAllLines(arq, new[] { "# comentario", "", "  C:\\a.exe  ", AppsFolder + "X!Y" });
            List<string> al = Alvos(LinhasDock(arq));
            Mac.Confere(al.Count == 2 && al[0] == @"C:\a.exe" && al[1] == AppsFolder + "X!Y", "le dock.txt: ignora # e linha vazia");
            List<string> ed = Edita(LinhasDock(arq), @"c:\A.EXE", false);
            ed = Edita(ed, @"C:\b.exe", true);
            File.WriteAllLines(arq, ed);
            List<string> rel = new List<string>(File.ReadAllLines(arq));
            Mac.Confere(rel.Contains("# comentario") && Alvos(rel).Count == 2 && Alvos(rel)[1] == @"C:\b.exe", "grava dock.txt sem perder comentario");
            List<string> pad = LinhasDock(Path.Combine(tmp, "novo.txt"));
            Mac.Confere(Alvos(pad).Count > 0 && Alvos(pad)[0] == Explorer, "cria dock.txt padrao com o Explorador");
        }
        finally { try { Directory.Delete(tmp, true); } catch (Exception) { } }
    }

    public static void Prova(string pasta)
    {
        Tela t = Desenha(Itens(CarregaFixos(), Win.Janelas()));
        Border fundo = new Border { Background = new SolidColorBrush(Color.FromRgb(0x5B, 0x6E, 0x80)), Padding = new Thickness(24), Child = t.Raiz };
        Layout(fundo); Aplica(t, -1, false);
        Mac.Grava(fundo, Path.Combine(pasta, "dock.png"));
        Aplica(t, t.Itens.Count > 1 ? 1 : -1, false); Layout(fundo);
        Mac.Grava(fundo, Path.Combine(pasta, "dock-mouse.png"));
    }

    // Agrupa janelas por programa: fixados primeiro, depois abertos da frente para tras.
    static List<Item> Monta(List<Fixo> fixos, List<Janela> js)
    {
        List<Item> l = new List<Item>();
        Dictionary<string, Item> abertos = new Dictionary<string, Item>();
        foreach (Fixo f in fixos) l.Add(new Item { Tipo = 1, Chave = "F:" + f.Alvo.ToLowerInvariant(), Alvo = f.Alvo, Rotulo = Nome(f.Alvo), Fixo = f });
        foreach (Janela j in js)
        {
            int i = Casa(j.Aumid, j.Exe, fixos);
            Item it;
            if (i >= 0) it = l[i];
            else
            {
                string k = "A:" + ChaveJanela(j.Aumid, j.Exe);
                if (!abertos.TryGetValue(k, out it))
                {
                    it = new Item { Tipo = 1, Chave = k, Alvo = j.Aumid != "" ? AppsFolder + j.Aumid : j.Exe, Rotulo = j.Exe != "" ? Nome(j.Exe) : j.Titulo, Aumid = j.Aumid, Exe = j.Exe };
                    abertos[k] = it; l.Add(it);
                }
            }
            it.Js.Add(j);
        }
        foreach (Item it in l) if (it.Fixo == null && !vistos.Contains(it.Chave)) vistos.Add(it.Chave);
        vistos.RemoveAll(delegate(string k) { return !abertos.ContainsKey(k); });
        l.Sort(fixos.Count, l.Count - fixos.Count, Comparer<Item>.Create(delegate(Item a, Item b) { return vistos.IndexOf(a.Chave).CompareTo(vistos.IndexOf(b.Chave)); }));
        return l;
    }

    // Indice do fixado que a janela representa (mesmo AUMID ou mesmo exe), ou -1.
    static int Casa(string aumid, string exe, List<Fixo> fixos)
    {
        for (int i = 0; i < fixos.Count; i++)
        {
            Fixo f = fixos[i];
            if (aumid != "" && string.Equals(aumid, f.Aumid, StringComparison.OrdinalIgnoreCase)) return i;
            if (exe != "" && string.Equals(exe, f.Exe, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    static string ChaveJanela(string aumid, string exe) { return (aumid != "" ? aumid : exe).ToLowerInvariant(); }

    static List<Item> Itens(List<Fixo> fixos, List<Janela> js)
    {
        List<Item> r = new List<Item> { new Item { Tipo = 0, Chave = "I" } };
        foreach (Item it in Monta(fixos, js))
        {
            it.Icone = it.Fixo != null ? Ico(it.Alvo) : IconeAberto(it.Aumid, it.Exe);
            if (it.Icone != null) r.Add(it);
        }
        r.Add(new Item { Tipo = 2, Chave = "S" });
        r.Add(new Item { Tipo = 3, Chave = "L", Icone = Ico("shell:RecycleBinFolder") });
        return r;
    }

    static string Assinatura(List<Item> l)
    {
        StringBuilder s = new StringBuilder();
        foreach (Item i in l) s.Append(i.Chave).Append(i.Js.Count > 0 ? "*" : "").Append('|');
        return s.ToString();
    }

    static void Atualiza()
    {
        List<Item> novos = Itens(CarregaFixos(), Win.Janelas());
        string a = Assinatura(novos);
        if (a != assinatura)
        {
            assinatura = a;
            tela = Desenha(novos);
            janela.Content = tela.Raiz;
        }
        else for (int i = 0; i < novos.Count; i++) tela.Itens[i].Js = novos[i].Js;
        Visibilidade();
    }

    static void Visibilidade()
    {
        if (!Win.Coberta(janela)) { revelado = false; Mostra(); }
        else if (!revelado) Esconde();
    }

    static void Mostra() { espreita.Stop(); if (!janela.IsVisible) janela.Show(); }
    static void Esconde() { if (janela.IsVisible) janela.Hide(); espreita.Start(); }

    static bool NaBorda()
    {
        POINT p; GetCursorPos(out p);
        Point d = PresentationSource.FromVisual(janela).CompositionTarget.TransformFromDevice.Transform(new Point(p.X, p.Y));
        return d.Y >= SystemParameters.PrimaryScreenHeight - 2 && d.X >= 0 && d.X < SystemParameters.PrimaryScreenWidth;
    }

    static void Posiciona()
    {
        janela.Left = 0; janela.Width = SystemParameters.PrimaryScreenWidth;
        janela.Top = SystemParameters.PrimaryScreenHeight - ALTURA - 8;
    }

    static Tela Desenha(List<Item> l)
    {
        Tela t = new Tela { Itens = l, Raiz = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom } };
        t.Nome = new TextBlock { Foreground = Brushes.White, FontSize = 12 };
        t.Rotulo = new Border { Background = new SolidColorBrush(Color.FromArgb(160, 30, 26, 48)), CornerRadius = new CornerRadius(6), Padding = new Thickness(6, 1, 6, 1), Opacity = 0, IsHitTestVisible = false, Child = t.Nome };
        Canvas band = new Canvas { Height = 50 }; // Canvas: o nome nao conta no tamanho, senao um nome longo empurraria o dock
        Canvas.SetBottom(t.Rotulo, 26);
        band.Children.Add(t.Rotulo);
        t.Raiz.Children.Add(band);

        // faixa: fundo rgba(30,26,48,.55), degrade branco 26%->16% e contorno 1px branco 34%
        StackPanel filas = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 6, 8, 6) };
        Border brilho = new Border { CornerRadius = new CornerRadius(22), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(87, 255, 255, 255)), Background = new LinearGradientBrush(Color.FromArgb(66, 255, 255, 255), Color.FromArgb(41, 255, 255, 255), new Point(0, 0), new Point(0, 1)) };
        Grid casca = new Grid();
        casca.Children.Add(brilho); casca.Children.Add(filas);
        Border faixa = new Border { CornerRadius = new CornerRadius(22), Background = new SolidColorBrush(Color.FromArgb(140, 30, 26, 48)), Child = casca };
        faixa.MouseLeave += delegate { Aplica(t, -1, true); };
        t.Raiz.Children.Add(faixa);

        for (int i = 0; i < l.Count; i++)
        {
            Item it = l[i]; int n = i;
            if (it.Tipo == 2)
            {
                Grid sep = new Grid { Width = 13 };
                sep.Children.Add(new Forma.Rectangle { Width = 1, Height = 36, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Fill = new SolidColorBrush(Color.FromArgb(107, 255, 255, 255)) });
                filas.Children.Add(sep); t.Slots.Add(sep); t.Escalas.Add(null);
                continue;
            }
            ScaleTransform esc = new ScaleTransform();
            Grid ic = new Grid { Width = 52, Height = 52, HorizontalAlignment = HorizontalAlignment.Center, RenderTransform = esc, RenderTransformOrigin = new Point(0.5, 1) };
            ic.Children.Add(Conteudo(it));
            Forma.Ellipse ponto = new Forma.Ellipse { Width = 4, Height = 4, Fill = Brushes.White, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, Visibility = it.Js.Count > 0 ? Visibility.Visible : Visibility.Hidden };
            StackPanel s = new StackPanel { Width = 52, Margin = new Thickness(4, 0, 4, 0), Background = Brushes.Transparent };
            s.Children.Add(ic); s.Children.Add(ponto);
            s.MouseEnter += delegate { Aplica(t, n, true); };
            s.MouseLeftButtonUp += delegate { Clica(it); };
            s.MouseRightButtonDown += delegate { if (janela != null) Win.Traz(new System.Windows.Interop.WindowInteropHelper(janela).Handle); /* com foco, o menu fecha ao clicar fora */ s.ContextMenu = it.Tipo == 1 ? Menu(it) : null; };
            filas.Children.Add(s); t.Slots.Add(s); t.Escalas.Add(esc);
        }
        return t;
    }

    static UIElement Conteudo(Item it)
    {
        if (it.Tipo == 0)
        {
            UniformGrid u = new UniformGrid { Rows = 3, Columns = 3, Margin = new Thickness(11) };
            for (int i = 0; i < 9; i++) u.Children.Add(new Forma.Rectangle { Margin = new Thickness(2), RadiusX = 2, RadiusY = 2, Fill = Brushes.White });
            return new Border { CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(Color.FromRgb(58, 62, 76)), Child = u };
        }
        Image im = new Image { Source = it.Icone, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality);
        return im;
    }

    // Amplia o sob o mouse a 1,5x e os vizinhos a 1,22x, a partir da base. sob -1 volta tudo a 1x.
    static void Aplica(Tela t, int sob, bool anima)
    {
        for (int i = 0; i < t.Escalas.Count; i++)
        {
            if (t.Escalas[i] == null) continue;
            int d = Math.Abs(i - sob);
            Anima(t.Escalas[i], sob < 0 ? 1 : d == 0 ? 1.5 : d == 1 ? 1.22 : 1, anima);
        }
        t.Rotulo.Opacity = sob < 0 ? 0 : 1;
        if (sob < 0) return;
        t.Nome.Text = t.Itens[sob].Tipo == 0 ? T("Iniciar", "Start") : t.Itens[sob].Tipo == 3 ? T("Lixeira", "Recycle Bin") : t.Itens[sob].Rotulo;
        FrameworkElement s = t.Slots[sob];
        t.Rotulo.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double x = s.TransformToAncestor(t.Raiz).Transform(new Point(s.ActualWidth / 2, 0)).X - t.Rotulo.DesiredSize.Width / 2;
        Canvas.SetLeft(t.Rotulo, x);
    }

    static void Anima(ScaleTransform s, double v, bool anima)
    {
        bool a = anima && SystemParameters.ClientAreaAnimation;
        s.BeginAnimation(ScaleTransform.ScaleXProperty, a ? new DoubleAnimation(v, TimeSpan.FromMilliseconds(80)) : null);
        s.BeginAnimation(ScaleTransform.ScaleYProperty, a ? new DoubleAnimation(v, TimeSpan.FromMilliseconds(80)) : null);
        if (!a) { s.ScaleX = v; s.ScaleY = v; }
    }

    static void Clica(Item it)
    {
        if (it.Tipo == 0) { Win.Teclas(0x11, 0x1B); return; } // Ctrl+Esc
        if (it.Tipo == 3) { Mac.Abre("explorer.exe", "shell:RecycleBinFolder"); return; }
        if (it.Js.Count == 0) { Mac.Abre(it.Alvo); return; }
        Janela frente = null;
        foreach (Janela j in it.Js) if (j.Ativa) frente = j;
        if (frente != null) Win.Minimiza(frente.H); else Win.Traz(it.Js[0].H);
    }

    static ContextMenu Menu(Item it)
    {
        ContextMenu m = new ContextMenu();
        foreach (Janela j in it.Js)
        {
            Janela k = j;
            m.Items.Add(Opcao(k.Titulo.Length > 60 ? k.Titulo.Substring(0, 57) + "..." : k.Titulo, delegate { Win.Traz(k.H); }));
        }
        if (it.Js.Count > 0) m.Items.Add(new Separator());
        m.Items.Add(Opcao(it.Fixo != null ? T("Remover do Dock", "Remove from Dock") : T("Fixar no Dock", "Keep in Dock"), delegate { Fixa(it, it.Fixo == null); }));
        m.Items.Add(Opcao(T("Nova janela", "New window"), delegate { Mac.Abre(it.Alvo); }));
        if (it.Js.Count > 0) m.Items.Add(Opcao(T("Fechar", "Close"), delegate { foreach (Janela j in it.Js) Win.Fecha(j.H); }));
        return m;
    }

    static MenuItem Opcao(string texto, RoutedEventHandler acao) { MenuItem m = new MenuItem { Header = texto }; m.Click += acao; return m; }
    static string T(string pt, string en) { return PT ? pt : en; }

    static void Fixa(Item it, bool fixar)
    {
        string alvo = fixar ? (it.Aumid != "" ? AppsFolder + it.Aumid : it.Exe) : it.Fixo.Alvo;
        if (alvo == "") return;
        File.WriteAllLines(Arquivo, Edita(LinhasDock(Arquivo), alvo, fixar));
        Atualiza();
    }

    // Tira ou poe um alvo sem mexer nas outras linhas (comentarios ficam).
    static List<string> Edita(List<string> linhas, string alvo, bool fixar)
    {
        List<string> r = new List<string>();
        foreach (string s in linhas) if (!string.Equals(s.Trim(), alvo, StringComparison.OrdinalIgnoreCase)) r.Add(s);
        if (fixar) r.Add(alvo);
        return r;
    }

    // Alvos do dock.txt: sem linhas vazias nem comentarios (#).
    static List<string> Alvos(IEnumerable<string> linhas)
    {
        List<string> l = new List<string>();
        foreach (string s in linhas) { string t = s.Trim(); if (t != "" && t[0] != '#') l.Add(t); }
        return l;
    }

    // Le o dock.txt; se nao existe, cria com os programas padrao.
    static List<string> LinhasDock(string arq)
    {
        if (!File.Exists(arq)) File.WriteAllLines(arq, Padrao());
        return new List<string>(File.ReadAllLines(arq));
    }

    static List<string> Padrao()
    {
        List<string> l = new List<string> { "# um alvo por linha: .exe, .lnk ou shell:AppsFolder\\AUMID", Explorer };
        string qa = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
        if (Directory.Exists(qa))
            foreach (string f in Directory.GetFiles(qa, "*.lnk")) // o atalho do Explorador some: alguns nao tem destino (shell)
                if (Path.GetFileNameWithoutExtension(f).IndexOf("Explor", StringComparison.OrdinalIgnoreCase) < 0 && !string.Equals(Resolve(f), Explorer, StringComparison.OrdinalIgnoreCase)) l.Add(f);
        l.Add(AppsFolder + "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel");
        return l;
    }

    static List<Fixo> CarregaFixos()
    {
        List<Fixo> l = new List<Fixo>();
        foreach (string t in Alvos(LinhasDock(Arquivo))) { Fixo f = FixoDe(t); if (Ico(f.Alvo) != null) l.Add(f); }
        return l;
    }

    static Fixo FixoDe(string alvo)
    {
        Fixo f;
        if (fixosCache.TryGetValue(alvo, out f)) return f;
        f = new Fixo { Alvo = alvo };
        if (alvo.StartsWith(AppsFolder, StringComparison.OrdinalIgnoreCase)) f.Aumid = alvo.Substring(AppsFolder.Length);
        else f.Exe = alvo.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? Resolve(alvo) : alvo;
        fixosCache[alvo] = f;
        return f;
    }

    static ImageSource Ico(string alvo)
    {
        ImageSource s;
        if (alvo == "") return null;
        if (!icones.TryGetValue(alvo, out s)) icones[alvo] = s = Win.Icone(alvo, 96);
        return s;
    }

    static ImageSource IconeAberto(string aumid, string exe) { return (aumid != "" ? Ico(AppsFolder + aumid) : null) ?? Ico(exe); }

    static string Nome(string s)
    {
        string n;
        if (!nomes.TryGetValue(s, out n)) nomes[s] = n = Win.Nome(s);
        return n;
    }

    static object Com(object o, string nome, BindingFlags f, params object[] a) { return o.GetType().InvokeMember(nome, f, null, o, a); }

    // Destino de um .lnk, por WScript.Shell em COM tardio.
    static string Resolve(string lnk)
    {
        try
        {
            object sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            object sc = Com(sh, "CreateShortcut", BindingFlags.InvokeMethod, lnk);
            string t = (string)Com(sc, "TargetPath", BindingFlags.GetProperty);
            Marshal.ReleaseComObject(sc); Marshal.ReleaseComObject(sh);
            return t ?? "";
        }
        catch (Exception e) { Mac.Log("lnk " + lnk + ": " + e.Message); return ""; }
    }

    static void CriaLnk(string arq, string alvo)
    {
        object sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        object sc = Com(sh, "CreateShortcut", BindingFlags.InvokeMethod, arq);
        Com(sc, "TargetPath", BindingFlags.SetProperty, alvo);
        Com(sc, "Save", BindingFlags.InvokeMethod);
    }

    static void Layout(FrameworkElement e)
    {
        e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        e.Arrange(new Rect(e.DesiredSize));
        e.UpdateLayout();
    }
}
