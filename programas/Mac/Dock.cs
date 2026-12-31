using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Forma = System.Windows.Shapes;

// Dock no estilo do Mac. Fixados vem de %LOCALAPPDATA%\VisualMac\dock.txt; icones trocados, de icones\icones.txt.
static class Dock
{
    const string AppsFolder = "shell:AppsFolder\\", Explorer = @"C:\Windows\explorer.exe";
    static readonly bool PT = CultureInfo.CurrentUICulture.Name.StartsWith("pt", StringComparison.OrdinalIgnoreCase);
    internal static readonly string Arquivo = Path.Combine(Mac.Dados, "dock.txt");
    static readonly Dictionary<string, ImageSource> icones = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, string> nomes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, DateTime> falhas = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase); // ultima tentativa sem icone
    static readonly Dictionary<string, Fixo> fixosCache = new Dictionary<string, Fixo>(StringComparer.OrdinalIgnoreCase);
    // Medidas em DIP tiradas da foto do dock a 125%: janela 207,2; faixa 68 a 7,2 da borda; icone 56 a cada 60.
    const double ALTURA = 207.2, MARGEM = 7.2, FAIXA = 68, CAIXA = 56, FOLGA = 2, DICA = 51, ESCONDIDO = 100;
    static Window janela;
    static DispatcherTimer espreita;
    static Tela tela;
    static string assinatura;
    static bool revelado, escondido, arrastando;
    static Grid raiz; // conteudo fixo da janela: o deslize de mostrar e esconder move so ele
    static readonly TranslateTransform desliza = new TranslateTransform();
    static readonly HashSet<IntPtr> atencao = new HashSet<IntPtr>(); // janelas piscando
    static uint msgShell;
    static string pastaIcones = Path.Combine(Mac.Dados, "icones");
    static Dictionary<string, string> trocas;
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
        public StackPanel Raiz; public Border Faixa, Rotulo; public TextBlock Nome;
        public List<Item> Itens; public List<FrameworkElement> Slots = new List<FrameworkElement>(); public List<ScaleTransform> Escalas = new List<ScaleTransform>();
        public List<TranslateTransform> Pulos = new List<TranslateTransform>(), Arrastos = new List<TranslateTransform>();
        public List<bool> Pulando = new List<bool>();
        public int Sob = -1, Pego = -1; public Point Ponto;
    }

    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] static extern bool RegisterShellHookWindow(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string s);

    public static void Abrir()
    {
        janela = new Window { Topmost = true, Height = ALTURA };
        Win.Enfeite(janela);
        janela.Background = null; // sem fundo: a area vazia deixa o clique passar
        Posiciona(); // antes de mostrar: a janela tem tamanho fixo e nunca anda, so o desenho no meio muda
        raiz = new Grid { RenderTransform = desliza };
        janela.Content = raiz;
        janela.Show();
        IntPtr h = new WindowInteropHelper(janela).Handle;
        msgShell = RegisterWindowMessage("SHELLHOOK");
        HwndSource.FromHwnd(h).AddHook(Gancho);
        RegisterShellHookWindow(h);
        janela.MouseLeave += delegate { if (revelado && Win.Coberta(janela)) { revelado = false; Esconde(); } };
        espreita = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        espreita.Tick += delegate { Espreita(); };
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

            Dictionary<string, string> tr = LeTrocas(new[] { "# x", "Iniciar = a.png", "Foo.App!Main=b.png", "semigual" });
            Mac.Confere(tr.Count == 2 && tr["iniciar"] == "a.png" && tr["FOO.APP!MAIN"] == "b.png", "le icones.txt");
            List<string> re = Reordena(new List<string> { "# topo", "a", "# meio", "b", "c" }, "C", "a");
            Mac.Confere(string.Join("|", re.ToArray()) == "# topo|c|# meio|a|b", "arrastar para a esquerda reordena sem mover comentario");
            re = Reordena(new List<string> { "a", "b", "", "c" }, "a", "c");
            Mac.Confere(string.Join("|", re.ToArray()) == "b|c||a", "arrastar para a direita reordena");
            ContextMenu cm = Claro(new ContextMenu()); cm.Items.Add(Opcao("x", delegate { })); cm.Items.Add(new Separator()); Layout(cm);
            Mac.Confere(cm.DesiredSize.Height >= 48, "menu claro monta");
            Mac.Confere(Embutido("Microsoft.WindowsNotepad_8wekyb3d8bbwe!App", "", true) == "notas", "embutido: AUMID do Bloco de Notas");
            Mac.Confere(Embutido("", "notepad.exe", true) == "notas", "embutido: so exe");
            Mac.Confere(Embutido("Contoso.Pwa_1", "msedge.exe", true) == null, "embutido: PWA do Edge nao vira navegador");
            Mac.Confere(Embutido("MSEdge", "msedge.exe", true) == "navegador", "embutido: MSEdge vira navegador");
            Mac.Confere(Embutido("Microsoft.WindowsNotepad_8wekyb3d8bbwe!App", "", false) == null, "embutidos=nao desliga");
            bool recursos = true;
            foreach (string nome in Embutidos.Values) recursos &= typeof(Dock).Assembly.GetManifestResourceStream("icone-" + nome + ".png") != null;
            Mac.Confere(recursos, "todo nome embutido tem recurso");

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

    // PASTA\dock.txt (opcional) escolhe os fixados; linha com * na frente aparece como aberto. PASTA\icones troca os icones.
    public static void Prova(string pasta)
    {
        string arq = Path.Combine(pasta, "dock.txt"), ic = Path.Combine(pasta, "icones");
        if (Directory.Exists(ic)) { pastaIcones = ic; trocas = null; }
        List<Fixo> fx = new List<Fixo>(); List<Janela> js = new List<Janela>();
        foreach (string linha in Alvos(File.Exists(arq) ? File.ReadAllLines(arq) : LinhasDock(Arquivo).ToArray()))
        {
            Fixo f = FixoDe(linha.TrimStart('*'));
            fx.Add(f);
            if (linha[0] == '*') js.Add(new Janela { Exe = f.Exe, Aumid = f.Aumid });
        }
        Tela t = Desenha(Itens(fx, js));
        Grid fundo = new Grid { Width = 1536, Height = ALTURA, Background = Brushes.Black };
        fundo.Children.Add(t.Raiz);
        Layout(fundo);
        Mac.Grava(fundo, Path.Combine(pasta, "dock.png"), 1.25);
        Aplica(t, t.Itens.Count > 2 ? 2 : -1, false); Layout(fundo);
        Mac.Grava(fundo, Path.Combine(pasta, "dock-mouse.png"), 1.25);
        ContextMenu m = Menu(t.Itens[1]); Layout(m);
        Mac.Grava(m, Path.Combine(pasta, "dock-menu.png"), 1.25);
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
            ImageSource troca = Trocado(Chaves(it)); // com troca, o icone do Windows nem e carregado
            it.Icone = troca ?? (it.Fixo != null ? Ico(it.Alvo) : IconeAberto(it.Aumid, it.Exe));
            if (it.Icone != null) r.Add(it);
        }
        r.Add(new Item { Tipo = 2, Chave = "S" });
        r.Add(new Item { Tipo = 3, Chave = "L" });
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
        if (arrastando) return;
        List<Janela> abertas = Win.Janelas();
        Win.Translucidas(abertas);
        List<Item> novos = Itens(CarregaFixos(), abertas);
        string a = Assinatura(novos);
        if (a != assinatura)
        {
            assinatura = a;
            tela = Desenha(novos);
            raiz.Children.Clear();
            raiz.Children.Add(tela.Raiz);
        }
        else for (int i = 0; i < novos.Count; i++) tela.Itens[i].Js = novos[i].Js;
        Pulos(novos);
        Visibilidade();
    }

    // Pula o programa que tem janela pedindo atencao; ativar ou fechar a janela encerra.
    static void Pulos(List<Item> l)
    {
        HashSet<IntPtr> vivas = new HashSet<IntPtr>();
        foreach (Item it in l) foreach (Janela j in it.Js) if (!j.Ativa && atencao.Contains(j.H)) vivas.Add(j.H);
        atencao.IntersectWith(vivas);
        for (int i = 0; i < tela.Pulos.Count; i++)
        {
            bool p = false;
            foreach (Janela j in tela.Itens[i].Js) if (atencao.Contains(j.H)) p = true;
            if (tela.Pulos[i] == null || p == tela.Pulando[i]) continue;
            tela.Pulando[i] = p;
            DoubleAnimationUsingKeyFrames k = null;
            if (p && SystemParameters.ClientAreaAnimation)
            {
                k = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(760), RepeatBehavior = RepeatBehavior.Forever };
                k.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                k.KeyFrames.Add(new SplineDoubleKeyFrame(-0.46 * CAIXA, KeyTime.FromPercent(0.45), new KeySpline(0.2, 0.7, 0.4, 1)));
                k.KeyFrames.Add(new SplineDoubleKeyFrame(0, KeyTime.FromPercent(1), new KeySpline(0.6, 0, 0.8, 0.3)));
            }
            tela.Pulos[i].BeginAnimation(TranslateTransform.YProperty, k);
        }
    }

    static IntPtr Gancho(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool tratado)
    {
        if (msg != msgShell) return IntPtr.Zero;
        int ev = w.ToInt32();
        if (ev == 0x8006 /*HSHELL_FLASH*/ && l != Win.GetForegroundWindow()) { if (atencao.Add(l)) Atualiza(); }
        else if ((ev == 4 || ev == 0x8004 /*ativada*/) && atencao.Remove(l)) Atualiza();
        return IntPtr.Zero;
    }

    static void Visibilidade()
    {
        if (!Win.Coberta(janela)) { revelado = false; Mostra(); }
        else if (!revelado) Esconde();
    }

    // So com uma janela cobrindo o dock: parar o mouse na borda revela; tirar o mouse de cima esconde depois de 800 ms.
    static int contagem;
    static void Espreita()
    {
        bool conta = escondido ? NaBorda() && !Win.TelaCheia() : Fora();
        contagem = conta ? contagem + 1 : 0;
        if (contagem < (escondido ? 2 : 5)) return;
        contagem = 0;
        if (escondido) { revelado = true; Mostra(); } else { revelado = false; Visibilidade(); }
    }

    static bool Fora() { POINT p; GetCursorPos(out p); return !arrastando && Ponto(p).Y < SystemParameters.PrimaryScreenHeight - ALTURA; }
    static Point Ponto(POINT p) { return PresentationSource.FromVisual(janela).CompositionTarget.TransformFromDevice.Transform(new Point(p.X, p.Y)); }

    static void Mostra()
    {
        if (!revelado) espreita.Stop();
        if (!escondido && janela.IsVisible) return;
        escondido = false;
        janela.Show();
        Desliza(0, null);
    }

    static void Esconde()
    {
        espreita.Start();
        if (escondido) return;
        escondido = true;
        Desliza(ESCONDIDO, delegate { if (escondido) janela.Hide(); });
    }

    static void Desliza(double y, Action fim)
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            desliza.BeginAnimation(TranslateTransform.YProperty, null); desliza.Y = y;
            if (fim != null) fim();
            return;
        }
        DoubleAnimation a = new DoubleAnimation(y, TimeSpan.FromMilliseconds(200)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
        if (fim != null) a.Completed += delegate { fim(); };
        desliza.BeginAnimation(TranslateTransform.YProperty, a);
    }

    static bool NaBorda()
    {
        POINT p; GetCursorPos(out p);
        Point d = Ponto(p);
        return d.Y >= SystemParameters.PrimaryScreenHeight - 2 && d.X >= 0 && d.X < SystemParameters.PrimaryScreenWidth;
    }

    static void Posiciona()
    {
        janela.Left = 0; janela.Width = SystemParameters.PrimaryScreenWidth;
        janela.Top = SystemParameters.PrimaryScreenHeight - ALTURA;
    }

    static Tela Desenha(List<Item> l)
    {
        Tela t = new Tela { Itens = l, Raiz = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, MARGEM) } };
        t.Nome = new TextBlock { Foreground = Cor(255, 0x1D, 0x1D, 0x1F), FontFamily = Mac.Fonte, FontSize = 17, FontWeight = FontWeights.SemiBold, LineHeight = 23, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 360 };
        t.Rotulo = new Border { Height = DICA, CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(0.5), BorderBrush = Cor(31, 0, 0, 0), Background = Cor(140, 246, 248, 252), Visibility = Visibility.Hidden, IsHitTestVisible = false,
            Child = new Border { CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(0.5), BorderBrush = Cor(204, 255, 255, 255), Padding = new Thickness(21, 13, 21, 13), Child = t.Nome } };
        Canvas band = new Canvas { Height = 79 }; // Canvas: o nome nao conta no tamanho, senao um nome longo empurraria o dock
        Canvas.SetBottom(t.Rotulo, 28); // 6 acima do icone ampliado
        band.Children.Add(t.Rotulo);
        t.Raiz.Children.Add(band);

        // faixa: rgba(30,26,48,.38), degrade branco 26%->16% e contorno branco 34%
        StackPanel filas = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 6, 4, 0), VerticalAlignment = VerticalAlignment.Top };
        Border brilho = new Border { CornerRadius = new CornerRadius(22), BorderThickness = new Thickness(0.5), BorderBrush = Cor(87, 255, 255, 255), Background = new LinearGradientBrush(Color.FromArgb(66, 255, 255, 255), Color.FromArgb(41, 255, 255, 255), 90) };
        Grid casca = new Grid();
        casca.Children.Add(brilho); casca.Children.Add(filas);
        Border faixa = new Border { Height = FAIXA, CornerRadius = new CornerRadius(22), Background = Cor(97, 30, 26, 48), Child = casca };
        t.Faixa = faixa;
        t.Raiz.Children.Add(faixa);

        for (int i = 0; i < l.Count; i++)
        {
            Item it = l[i];
            if (it.Tipo == 2)
            {
                Grid sep = new Grid { Width = 30, Height = CAIXA, VerticalAlignment = VerticalAlignment.Top };
                sep.Children.Add(new Forma.Rectangle { Width = 1.6, RadiusX = 0.8, RadiusY = 0.8, Margin = new Thickness(0, 0.4, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Fill = Cor(107, 255, 255, 255) });
                filas.Children.Add(sep); t.Slots.Add(sep); t.Escalas.Add(null); t.Pulos.Add(null); t.Arrastos.Add(null); t.Pulando.Add(false);
                continue;
            }
            ScaleTransform esc = new ScaleTransform();
            TranslateTransform pulo = new TranslateTransform(), arrasto = new TranslateTransform();
            TransformGroup tg = new TransformGroup(); tg.Children.Add(esc); tg.Children.Add(pulo);
            Grid ic = new Grid { Width = CAIXA, Height = CAIXA, RenderTransform = tg, RenderTransformOrigin = new Point(0.5, 1) };
            ic.Children.Add(Conteudo(it));
            Forma.Ellipse ponto = new Forma.Ellipse { Width = 4, Height = 4, Fill = Cor(230, 255, 255, 255), Margin = new Thickness(0, 0.8, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, Visibility = it.Js.Count > 0 ? Visibility.Visible : Visibility.Hidden };
            // ponytail: o vao de 13 depois do Explorador copia a foto (secao esquerda separada); secoes de verdade so se pedirem
            double vao = string.Equals(it.Alvo, Explorer, StringComparison.OrdinalIgnoreCase) && l[i + 1 < l.Count ? i + 1 : i].Tipo == 1 ? 13 : 0;
            StackPanel s = new StackPanel { Width = CAIXA, Margin = new Thickness(FOLGA, 0, FOLGA + vao, 0), Background = Brushes.Transparent, RenderTransform = arrasto };
            s.Children.Add(ic); s.Children.Add(ponto);
            filas.Children.Add(s); t.Slots.Add(s); t.Escalas.Add(esc); t.Pulos.Add(pulo); t.Arrastos.Add(arrasto); t.Pulando.Add(false);
        }
        Eventos(t);
        return t;
    }

    // Todo o mouse passa pela faixa e vale o icone de centro mais proximo: a ampliacao nao faz o alvo tremer.
    static void Eventos(Tela t)
    {
        t.Faixa.MouseMove += delegate(object o, MouseEventArgs e)
        {
            double x = e.GetPosition(t.Faixa).X;
            if (t.Pego >= 0 && e.LeftButton == MouseButtonState.Pressed)
            {
                double dx = x - t.Ponto.X;
                if (!arrastando && Math.Abs(dx) > SystemParameters.MinimumHorizontalDragDistance && t.Itens[t.Pego].Fixo != null)
                {
                    arrastando = true; t.Faixa.CaptureMouse(); Aplica(t, -1, false); Panel.SetZIndex(t.Slots[t.Pego], 2);
                }
                if (arrastando) { t.Arrastos[t.Pego].X = dx; return; }
            }
            int n = Sob(t, x);
            if (n != t.Sob) Aplica(t, n, true);
        };
        t.Faixa.MouseLeave += delegate { if (!arrastando) { t.Pego = -1; Aplica(t, -1, true); } };
        t.Faixa.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { t.Ponto = e.GetPosition(t.Faixa); t.Pego = Sob(t, t.Ponto.X); };
        t.Faixa.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e)
        {
            double x = e.GetPosition(t.Faixa).X;
            int de = t.Pego; t.Pego = -1;
            if (de < 0) return;
            if (!arrastando) { if (de == Sob(t, x)) Clica(t.Itens[de]); return; }
            arrastando = false; t.Faixa.ReleaseMouseCapture(); t.Arrastos[de].X = 0;
            int para = -1; double menor = double.MaxValue;
            for (int i = 0; i < t.Itens.Count; i++)
                if (t.Itens[i].Fixo != null && Math.Abs(x - Centro(t, i)) < menor) { menor = Math.Abs(x - Centro(t, i)); para = i; }
            if (para >= 0 && para != de) Grava(Reordena(LinhasDock(Arquivo), t.Itens[de].Fixo.Alvo, t.Itens[para].Fixo.Alvo));
            Atualiza();
        };
        t.Faixa.LostMouseCapture += delegate { if (!arrastando) return; arrastando = false; if (t.Pego >= 0) t.Arrastos[t.Pego].X = 0; t.Pego = -1; };
        t.Faixa.MouseDown += delegate(object o, MouseButtonEventArgs e)
        {
            int n = Sob(t, e.GetPosition(t.Faixa).X);
            if (e.ChangedButton == MouseButton.Middle && n >= 0 && t.Itens[n].Tipo == 1) Mac.Abre(t.Itens[n].Alvo);
        };
        t.Faixa.MouseRightButtonUp += delegate(object o, MouseButtonEventArgs e)
        {
            int n = Sob(t, e.GetPosition(t.Faixa).X);
            if (n >= 0 && t.Itens[n].Tipo == 0) n = -1; // Iniciar: menu do Visual Mac (e daqui que se chega aos Ajustes)
            if (n >= 0 && t.Itens[n].Tipo != 1) return;
            if (janela != null) Win.Traz(new WindowInteropHelper(janela).Handle); // com foco, o menu fecha ao clicar fora
            ContextMenu m = n < 0 ? Barra.Menu() : Menu(t.Itens[n]);
            if (n >= 0) { m.PlacementTarget = t.Slots[n]; m.Placement = System.Windows.Controls.Primitives.PlacementMode.Top; }
            Claro(m).IsOpen = true;
            e.Handled = true;
        };
    }

    static double Centro(Tela t, int i) { return t.Slots[i].TransformToAncestor(t.Faixa).Transform(new Point(t.Slots[i].ActualWidth / 2, 0)).X - t.Arrastos[i].X; }

    static int Sob(Tela t, double x)
    {
        for (int i = 0; i < t.Itens.Count; i++)
            if (t.Itens[i].Tipo != 2 && Math.Abs(x - Centro(t, i)) <= CAIXA / 2 + FOLGA) return i;
        return -1;
    }

    static Brush Cor(byte a, byte r, byte g, byte b) { SolidColorBrush s = new SolidColorBrush(Color.FromArgb(a, r, g, b)); s.Freeze(); return s; }

    static UIElement Conteudo(Item it)
    {
        ImageSource troca = Trocado(Chaves(it));
        if (troca != null) return Imagem(troca, CAIXA);
        if (it.Tipo == 0) return Desenho(
            Traco("M 14,34 C 17,29 27,29 34.5,33.5 C 40,37 48,37 55,34 C 53,46 45,54.5 34.5,54.5 C 24,54.5 15,46 14,34 Z", Cor(255, 63, 63, 63), null, 0),
            Traco("M 34.5,33.5 C 40,28 49,28 55,34 C 48,38 40,37 34.5,33.5 Z", Cor(255, 38, 38, 38), null, 0),
            Traco("M 16,31.5 C 20,28.5 27,29.5 34.5,33.5", null, Cor(255, 44, 44, 46), 1.8),
            Traco("M 11.6,34.5 A 23.4,23.4 0 1 1 58.4,34.5 A 23.4,23.4 0 1 1 11.6,34.5 Z", null, Cor(255, 235, 235, 235), 2.2));
        if (it.Tipo == 3)
        {
            Brush aro = Cor(255, 176, 184, 194);
            return Desenho(
                Traco("M 30.8,15 L 31.5,12 Q 32,11 34,11.2 L 42,12.5 Q 44,13 44,15 L 43.8,18", null, Cor(255, 154, 163, 174), 1.6),
                Traco("M 22,19 L 31,18 L 30,27 L 21,27 Z M 32.5,21 L 45.5,21 L 45.5,27 L 32.5,27 Z M 47,23 L 50,23.5 L 50,27 L 47,27 Z", Brushes.White, null, 0),
                Traco("M 18,13.6 L 54.6,22.8", null, Cor(255, 200, 206, 214), 4.8),
                Traco("M 16.5,26 L 52.5,26 L 49.6,57 Q 49.4,59 47,59 L 22.6,59 Q 20.4,59 20.2,57 Z", new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromRgb(0xE3, 0xE6, 0xEA), 0), new GradientStop(Color.FromRgb(0xF4, 0xF5, 0xF7), 0.45), new GradientStop(Color.FromRgb(0xD6, 0xDA, 0xE0), 1) }, 0), null, 0),
                Traco("M 16.5,27 L 52.5,27", null, Cor(255, 169, 177, 188), 2),
                Traco("M 32,40 L 34,37.5 L 37,37.5 L 39.5,42 M 41.5,44.5 L 43,47.5 L 41,49.5 L 37,49.5 M 33,49.5 L 29,49.5 L 27.5,47.5 L 30,43", null, aro, 2.8));
        }
        if (Cheio(it.Icone)) return Imagem(it.Icone, CAIXA);
        Border placa = new Border { Width = 46.4, Height = 46.4, CornerRadius = new CornerRadius(11), Background = new LinearGradientBrush(Color.FromRgb(0xFE, 0xFE, 0xFE), Color.FromRgb(0xE8, 0xE8, 0xE8), 90), Child = Imagem(it.Icone, 34) };
        return placa;
    }

    // Desenho proprio nas medidas da foto: caixa de 70 px (56 DIP).
    static UIElement Desenho(params UIElement[] formas)
    {
        Canvas c = new Canvas { Width = 70, Height = 70 };
        foreach (UIElement f in formas) c.Children.Add(f);
        return new Viewbox { Child = c };
    }

    static Forma.Path Traco(string d, Brush cheio, Brush linha, double grossura)
    {
        return new Forma.Path { Data = Geometry.Parse(d), Fill = cheio, Stroke = linha, StrokeThickness = grossura, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
    }

    static Image Imagem(ImageSource s, double lado)
    {
        Image im = new Image { Source = s, Width = lado, Height = lado, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality);
        return im;
    }

    // Quadrado cheio (ainda que de cantos redondos): opaco no meio das bordas e perto dos cantos.
    static bool Cheio(ImageSource s)
    {
        BitmapSource b = s as BitmapSource;
        if (b == null) return false;
        if (b.Format != PixelFormats.Bgra32) b = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0);
        byte[] p = new byte[4];
        foreach (double[] q in new[] { new[] { .5, .04 }, new[] { .5, .96 }, new[] { .04, .5 }, new[] { .96, .5 }, new[] { .12, .12 }, new[] { .88, .12 }, new[] { .12, .88 }, new[] { .88, .88 } })
        {
            b.CopyPixels(new Int32Rect((int)(q[0] * (b.PixelWidth - 1)), (int)(q[1] * (b.PixelHeight - 1)), 1, 1), p, 4, 0);
            if (p[3] < 200) return false;
        }
        return true;
    }

    static string[] Chaves(Item it)
    {
        if (it.Tipo == 0) return new[] { "iniciar" };
        if (it.Tipo == 3) return new[] { "lixeira" };
        string aumid = it.Fixo != null ? it.Fixo.Aumid : it.Aumid, exe = it.Fixo != null ? it.Fixo.Exe : it.Exe;
        if (aumid == "" && it.Js.Count > 0) aumid = it.Js[0].Aumid;
        exe = Path.GetFileName(exe);
        return new[] { aumid, exe, it.Fixo != null && it.Fixo.Aumid == "" ? exe : "" }; // 3a: fixado pelo .exe, vale mesmo se a janela tiver outro AUMID (perfil do Edge)
    }

    // Icones embutidos (compilar.cmd): AUMID ou exe -> nome do recurso icone-NOME.png.
    static readonly Dictionary<string, string> Embutidos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "Microsoft.Windows.Explorer", "explorador" }, { "explorer.exe", "explorador" },
        { "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel", "configuracoes" }, { "SystemSettings.exe", "configuracoes" },
        { "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App", "notas" }, { "notepad.exe", "notas" },
        { "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", "calculadora" }, { "CalculatorApp.exe", "calculadora" }, { "calc.exe", "calculadora" },
        { "Microsoft.WindowsCamera_8wekyb3d8bbwe!App", "camera" }, { "WindowsCamera.exe", "camera" },
        { "Microsoft.ScreenSketch_8wekyb3d8bbwe!App", "captura" }, { "SnippingTool.exe", "captura" },
        { "Microsoft.WindowsAlarms_8wekyb3d8bbwe!App", "relogio" },
        { "Microsoft.WindowsStore_8wekyb3d8bbwe!App", "loja" }, { "WinStore.App.exe", "loja" },
        { "Microsoft.Paint_8wekyb3d8bbwe!App", "paint" }, { "mspaint.exe", "paint" },
        { "Microsoft.WindowsTerminal_8wekyb3d8bbwe!App", "terminal" }, { "WindowsTerminal.exe", "terminal" },
        { "Microsoft.Windows.Photos_8wekyb3d8bbwe!App", "fotos" },
        { "Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic", "midia" }, { "Microsoft.Media.Player.exe", "midia" },
        { "Microsoft.WindowsSoundRecorder_8wekyb3d8bbwe!App", "gravador" }, { "VoiceRecorder.exe", "gravador" },
        { "Taskmgr.exe", "tarefas" },
        { "Microsoft.SecHealthUI_8wekyb3d8bbwe!SecHealthUI", "seguranca" }, { "SecHealthUI.exe", "seguranca" },
        { "MSEdge", "navegador" }, { "msedge.exe", "navegador" },
        { "Microsoft.OutlookForWindows_8wekyb3d8bbwe!Microsoft.OutlookforWindows", "email" }, { "olk.exe", "email" },
    };

    // Nome do embutido do programa, ou null. AUMID vence exe: AUMID desconhecido (PWA do Edge) nao cai no msedge.exe.
    static string Embutido(string aumid, string exe, bool ligado)
    {
        string n = null;
        if (!ligado) return null;
        if (aumid != "") Embutidos.TryGetValue(aumid, out n);
        else if (exe != "") Embutidos.TryGetValue(exe, out n);
        return n;
    }

    // PNG trocado pelo usuario para a primeira chave que houver; sem troca, o embutido; senao null. icones.txt: chave=arquivo.png
    public static ImageSource Trocado(params string[] chaves)
    {
        try
        {
            string txt = Path.Combine(pastaIcones, "icones.txt"), arq;
            if (trocas == null) trocas = LeTrocas(File.Exists(txt) ? File.ReadAllLines(txt) : new string[0]); // lido uma vez: reinicie para trocar
            foreach (string k in chaves)
            {
                if (!trocas.TryGetValue(k, out arq)) continue;
                ImageSource s;
                arq = Path.Combine(pastaIcones, Path.GetFileName(arq));
                if (icones.TryGetValue(arq, out s)) return s;
                icones[arq] = null; // se falhar, nao tenta de novo a cada redesenho
                return icones[arq] = Decodifica(File.ReadAllBytes(arq));
            }
            // chaves: AUMID e nome do exe (Chaves)
            bool ligado = !(trocas.TryGetValue("embutidos", out arq) && string.Equals(arq, "nao", StringComparison.OrdinalIgnoreCase));
            string emb = Embutido(chaves[0], chaves.Length > 1 ? chaves[1] : "", ligado) ?? Embutido("", chaves.Length > 2 ? chaves[2] : "", ligado);
            if (emb != null) return Embutida(emb);
        }
        catch (Exception e) { Mac.Log("icones: " + e.Message); }
        return null;
    }

    // Icone embutido no Mac.exe. Falha vira null e nao tenta de novo.
    internal static ImageSource Embutida(string nome)
    {
        string r = "icone-" + nome + ".png";
        ImageSource s;
        if (icones.TryGetValue(r, out s)) return s;
        icones[r] = null;
        try
        {
            using (Stream st = typeof(Dock).Assembly.GetManifestResourceStream(r))
            using (MemoryStream m = new MemoryStream())
            {
                if (st == null) throw new FileNotFoundException("recurso faltando", r);
                st.CopyTo(m);
                return icones[r] = Decodifica(m.ToArray());
            }
        }
        catch (Exception e) { Mac.Log("icone " + r + ": " + e.Message); return null; }
    }

    // Decodifica no tamanho que precisa: nunca amplia, no maximo 192 px de largura.
    static BitmapImage Decodifica(byte[] bytes)
    {
        int w;
        using (MemoryStream m = new MemoryStream(bytes))
            w = BitmapDecoder.Create(m, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0].PixelWidth;
        BitmapImage b = new BitmapImage();
        b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = new MemoryStream(bytes); b.DecodePixelWidth = Math.Min(w, 192); b.EndInit(); b.Freeze();
        return b;
    }

    static Dictionary<string, string> LeTrocas(string[] linhas)
    {
        Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string s in Alvos(linhas)) { int i = s.IndexOf('='); if (i > 0) d[s.Substring(0, i).Trim()] = s.Substring(i + 1).Trim(); }
        return d;
    }

    // Amplia o sob o mouse a 1,5x e os vizinhos a 1,22x, a partir da base. sob -1 volta tudo a 1x.
    static void Aplica(Tela t, int sob, bool anima)
    {
        t.Sob = sob;
        for (int i = 0; i < t.Escalas.Count; i++)
        {
            if (t.Escalas[i] == null) continue;
            int d = Math.Abs(i - sob);
            Panel.SetZIndex(t.Slots[i], sob >= 0 && d < 2 ? 2 - d : 0);
            Anima(t.Escalas[i], sob < 0 ? 1 : d == 0 ? 1.5 : d == 1 ? 1.22 : 1, anima);
        }
        t.Rotulo.Visibility = sob < 0 ? Visibility.Hidden : Visibility.Visible;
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
        DoubleAnimation d = a ? new DoubleAnimation(v, TimeSpan.FromMilliseconds(60)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } } : null;
        s.BeginAnimation(ScaleTransform.ScaleXProperty, d);
        s.BeginAnimation(ScaleTransform.ScaleYProperty, d);
        if (!a) { s.ScaleX = v; s.ScaleY = v; }
    }

    static void Clica(Item it)
    {
        if (it.Tipo == 0) { Iniciar.Alterna(); return; }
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
        if (it.Js.Count > 0)
        {
            MenuItem f = Opcao(T("Fechar", "Close"), delegate { foreach (Janela j in it.Js) Win.Fecha(j.H); });
            f.Foreground = Cor(255, 0xFF, 0x3B, 0x30);
            m.Items.Add(f);
        }
        return Claro(m);
    }

    const string EstiloMenu = @"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style TargetType='ContextMenu'>
    <Setter Property='Foreground' Value='#1D1D1F'/><Setter Property='FontSize' Value='13'/><Setter Property='FontWeight' Value='Medium'/><Setter Property='HasDropShadow' Value='False'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ContextMenu'>
      <Border CornerRadius='20' Background='#9EF6F8FC' BorderBrush='#1F000000' BorderThickness='0.5' MinWidth='180'>
        <Border CornerRadius='20' BorderBrush='#CCFFFFFF' BorderThickness='0.5' Padding='5'><StackPanel IsItemsHost='True'/></Border>
      </Border>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='MenuItem'>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='MenuItem'>
      <Border x:Name='f' CornerRadius='9' Padding='10,8' MinHeight='36' Background='Transparent'><ContentPresenter ContentSource='Header' VerticalAlignment='Center'/></Border>
      <ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='f' Property='Background' Value='#0F000000'/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='{x:Static MenuItem.SeparatorStyleKey}' TargetType='Separator'>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Separator'><Border Height='1' Margin='10,5' Background='#1F000000'/></ControlTemplate></Setter.Value></Setter>
  </Style>
</ResourceDictionary>";

    public static ContextMenu Claro(ContextMenu m)
    {
        ResourceDictionary r = (ResourceDictionary)XamlReader.Parse(EstiloMenu);
        m.Resources = r;
        m.Style = (Style)r[typeof(ContextMenu)];
        m.FontFamily = Mac.Fonte;
        return m;
    }

    static MenuItem Opcao(string texto, RoutedEventHandler acao) { MenuItem m = new MenuItem { Header = texto }; m.Click += acao; return m; }
    static string T(string pt, string en) { return PT ? pt : en; }

    // Grava ao lado e troca: queda de energia no meio nao corta o dock.txt.
    static void Grava(List<string> linhas)
    {
        try { File.WriteAllLines(Arquivo + ".tmp", linhas); File.Replace(Arquivo + ".tmp", Arquivo, null); }
        catch (Exception e) { Mac.Log("dock.txt: " + e.Message); }
    }

    static void Fixa(Item it, bool fixar)
    {
        string alvo = fixar ? (it.Aumid != "" && Ico(AppsFolder + it.Aumid) != null ? AppsFolder + it.Aumid : it.Exe) : it.Fixo.Alvo;
        if (alvo == "") return;
        Grava(Edita(LinhasDock(Arquivo), alvo, fixar));
        Atualiza();
    }

    // Tira ou poe um alvo sem mexer nas outras linhas (comentarios ficam).
    internal static List<string> Edita(List<string> linhas, string alvo, bool fixar)
    {
        List<string> r = new List<string>();
        foreach (string s in linhas) if (!string.Equals(s.Trim(), alvo, StringComparison.OrdinalIgnoreCase)) r.Add(s);
        if (fixar) r.Add(alvo);
        return r;
    }

    // Move um alvo para o lugar de outro; comentarios e linhas vazias ficam onde estao.
    internal static List<string> Reordena(List<string> linhas, string alvo, string destino)
    {
        List<string> a = Alvos(linhas), r = new List<string>(linhas);
        int de = a.FindIndex(delegate(string s) { return string.Equals(s, alvo, StringComparison.OrdinalIgnoreCase); });
        int para = a.FindIndex(delegate(string s) { return string.Equals(s, destino, StringComparison.OrdinalIgnoreCase); });
        if (de < 0 || para < 0) return r;
        string x = a[de]; a.RemoveAt(de); a.Insert(para, x);
        for (int i = 0, n = 0; i < r.Count; i++) if (Alvos(new[] { r[i] }).Count > 0) r[i] = a[n++];
        return r;
    }

    // Alvos do dock.txt: sem linhas vazias nem comentarios (#).
    internal static List<string> Alvos(IEnumerable<string> linhas)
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

    internal static List<string> FixadosAlvos() { return Alvos(LinhasDock(Arquivo)); }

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

    internal static ImageSource Ico(string alvo)
    {
        ImageSource s;
        if (alvo == "") return null;
        if (icones.TryGetValue(alvo, out s) && s != null) return s;
        // Sem icone (o shell ainda sobe no logon): nao guarda null; tenta de novo so depois de 10 s, nao a cada quadro.
        DateTime falha;
        if (falhas.TryGetValue(alvo, out falha) && (DateTime.Now - falha).TotalSeconds < 10) return null;
        s = Win.Icone(alvo, 128);
        if (s != null) icones[alvo] = s; else falhas[alvo] = DateTime.Now;
        return s;
    }

    // Exe de um atalho fixado no menu Iniciar. O do Explorador nao tem destino: e reconhecido pelo nome do arquivo.
    internal static string ExeDe(string lnk)
    {
        string e = FixoDe(lnk).Exe;
        return string.IsNullOrEmpty(e) && lnk.EndsWith("\\File Explorer.lnk", StringComparison.OrdinalIgnoreCase) ? Explorer : e;
    }

    static ImageSource IconeAberto(string aumid, string exe) { return (aumid != "" ? Ico(AppsFolder + aumid) : null) ?? Ico(exe); }

    internal static string Nome(string s)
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

    // Argumentos de um .lnk; com 'novo', grava.
    internal static string ArgsLnk(string arq, string novo = null)
    {
        object sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        object sc = Com(sh, "CreateShortcut", BindingFlags.InvokeMethod, arq);
        if (novo != null) { Com(sc, "Arguments", BindingFlags.SetProperty, novo); Com(sc, "Save", BindingFlags.InvokeMethod); }
        string r = (string)Com(sc, "Arguments", BindingFlags.GetProperty) ?? "";
        Marshal.ReleaseComObject(sc); Marshal.ReleaseComObject(sh);
        return r;
    }

    internal static void CriaLnk(string arq, string alvo)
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
