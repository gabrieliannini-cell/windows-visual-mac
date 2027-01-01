using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Microsoft.Win32;

// Ajustes do Visual Mac: janela com lateral, no vidro da Central. Cada controle grava so o arquivo dele e preserva o resto.
static class Ajustes
{
    const double W = 760, H = 520, Lateral = 190;
    const string Projeto = "https://github.com/gabrieliannini-cell/windows-visual-mac";
    static readonly bool Pt = CultureInfo.CurrentUICulture.Name.StartsWith("pt", StringComparison.OrdinalIgnoreCase);
    static string T(string pt, string en) { return Pt ? pt : en; }

    static readonly Color Verde = Color.FromRgb(0x34, 0xC7, 0x59), Apagado = Color.FromArgb(0x29, 0x78, 0x78, 0x80), Vermelho = Color.FromRgb(0xFF, 0x3B, 0x30);
    static readonly string[] BarraPadrao = { "bateria", "central" }, ChavesBarra = { "nome", "volume", "rede", "bateria", "central", "data" };
    static readonly string[] NomesEmbutidos = { "explorador", "configuracoes", "notas", "calculadora", "camera", "captura", "relogio", "loja", "paint", "terminal", "fotos", "midia", "gravador", "tarefas", "seguranca", "navegador", "email" };
    static readonly Style Focal = EstiloFoco();

    sealed class Secao { public string Id, Pt, En, Icone; public Color Cor; }
    static readonly Secao[] Secoes =
    {
        new Secao { Id = "geral", Pt = "Geral", En = "General", Icone = "engrenagem", Cor = Color.FromRgb(0x8E, 0x8E, 0x93) },
        new Secao { Id = "janelas", Pt = "Janelas", En = "Windows", Icone = "contraste", Cor = Color.FromRgb(0x0A, 0x84, 0xFF) },
        new Secao { Id = "widgets", Pt = "Widgets", En = "Widgets", Icone = "bateria", Cor = Color.FromRgb(0x00, 0xC7, 0xBE) },
        new Secao { Id = "barra", Pt = "Barra", En = "Menu bar", Icone = "bandeja", Cor = Color.FromRgb(0x5E, 0x5C, 0xE6) },
        new Secao { Id = "dock", Pt = "Dock", En = "Dock", Icone = "dock", Cor = Color.FromRgb(0x32, 0xAD, 0xE6) },
        new Secao { Id = "icones", Pt = "\u00CDcones", En = "Icons", Icone = "grade", Cor = Color.FromRgb(0xFF, 0x9F, 0x0A) },
        new Secao { Id = "fundo", Pt = "Fundo", En = "Wallpaper", Icone = "video", Cor = Color.FromRgb(0xBF, 0x5A, 0xF2) },
        new Secao { Id = "iniciar", Pt = "Menu Iniciar", En = "Start menu", Icone = "lista", Cor = Color.FromRgb(0x30, 0xD1, 0x58) },
        new Secao { Id = "extras", Pt = "Programas", En = "Add-ons", Icone = "play", Cor = Color.FromRgb(0xFF, 0x45, 0x3A) },
        new Secao { Id = "sobre", Pt = "Sobre", En = "About", Icone = "info", Cor = Color.FromRgb(0xFF, 0x37, 0x5F) }
    };

    // Dados da tela: lidos dos arquivos, ou falsos na prova.
    sealed class Dk { public string Alvo, Nome; public ImageSource Icone; }
    sealed class Extra { public string Id, Lnk, Args; public bool Ligado; }
    sealed class Est
    {
        public bool Inicio, Widgets, Embutidos, Tecla, Esconde, Transp;
        public int Nivel, Volume;
        public HashSet<string> Nao = new HashSet<string>(); // chaves desligadas em ajustes.txt
        public List<Extra> Extras = new List<Extra>();
        public string Video;
        public List<string> Itens = new List<string>();
        public List<Dk> Dock = new List<Dk>();
    }

    static Window janela;
    static Border raiz, faixa;
    static string secao = "geral";
    static bool precisaReiniciar; // algo que o programa so le na partida mudou

    // ---- arquivos ----

    static string Arq(string nome) { return Path.Combine(Mac.Dados, nome); }
    static string ArqIcones() { return Path.Combine(Mac.Dados, "icones", "icones.txt"); }
    static string LnkInicio(string pasta) { return Path.Combine(pasta, "Visual Mac - Mac.lnk"); }

    static string[] Linhas(string arq)
    {
        try { return File.Exists(arq) ? File.ReadAllLines(arq) : null; }
        catch (Exception e) { Mac.Log(arq + ": " + e.Message); return null; }
    }

    // Valor de "chave=valor"; null se a chave nao existe.
    static string Valor(string arq, string chave)
    {
        string[] l = Linhas(arq);
        if (l != null)
            foreach (string s in l)
            {
                int i = s.IndexOf('=');
                if (i > 0 && string.Equals(s.Substring(0, i).Trim(), chave, StringComparison.OrdinalIgnoreCase)) return s.Substring(i + 1).Trim();
            }
        return null;
    }

    static bool LigadoEm(string arq, string chave) { return Valor(arq, chave) != "nao"; }

    // Forca da transparencia, 0 a 100.
    public static int Nivel()
    {
        int n;
        return int.TryParse(Valor(Arq("ajustes.txt"), "transparencia-nivel"), out n) ? Math.Max(0, Math.Min(100, n)) : Win.NivelPadrao;
    }

    // Liga/desliga em ajustes.txt (ex.: "widgets=nao"). Usado pelo Mac.exe na partida.
    public static bool Ligado(string chave) { return LigadoEm(Arq("ajustes.txt"), chave); }

    // Troca "chave=valor" no lugar; valor null tira a linha. O resto (comentarios, outras chaves) fica como esta.
    static List<string> PonChave(List<string> l, string chave, string valor)
    {
        List<string> r = new List<string>();
        bool posta = false;
        foreach (string s in l)
        {
            int i = s.IndexOf('=');
            if (i > 0 && string.Equals(s.Substring(0, i).Trim(), chave, StringComparison.OrdinalIgnoreCase))
            {
                if (valor != null && !posta) { r.Add(chave + "=" + valor); posta = true; }
                continue;
            }
            r.Add(s);
        }
        if (valor != null && !posta) r.Add(chave + "=" + valor);
        return r;
    }

    // Grava ao lado e troca: queda de energia no meio nao corta o arquivo. Sem o arquivo, parte de 'padrao'.
    static bool Edita(string arq, Func<List<string>, List<string>> muda, string[] padrao)
    {
        try
        {
            string[] atual = File.Exists(arq) ? File.ReadAllLines(arq) : (padrao ?? new string[0]);
            List<string> nova = muda(new List<string>(atual));
            Directory.CreateDirectory(Path.GetDirectoryName(arq));
            string tmp = arq + ".tmp";
            File.WriteAllLines(tmp, nova);
            if (File.Exists(arq)) File.Replace(tmp, arq, null); else File.Move(tmp, arq);
            return true;
        }
        catch (Exception e) { Mac.Log(arq + ": " + e.Message); return false; }
    }

    // Atalho na pasta Inicializar, com o mesmo nome e destino do instalar.ps1.
    static void Atalho(string pasta, bool ligar)
    {
        string lnk = LnkInicio(pasta);
        if (ligar) Dock.CriaLnk(lnk, System.Reflection.Assembly.GetEntryAssembly().Location); // o exe em execucao, onde quer que esteja
        else if (File.Exists(lnk)) File.Delete(lnk);
    }

    static bool Tenta(Action a)
    {
        try { a(); return true; }
        catch (Exception e) { Mac.Log("ajustes: " + e.Message); return false; }
    }

    static bool Marca(bool ok) { if (ok) precisaReiniciar = true; return ok; }

    // ---- programas companheiros (Bolinhas, Gestos, SomTeclas) ----

    static readonly string[] IdsExtras = { "Bolinhas", "Gestos", "SomTeclas" };
    static readonly string[] ChavesWidgets = { "widget-calendario", "widget-limites", "widget-consumo" };

    // O instalador usa "Visual Mac - X.lnk"; quem instalou a mao, "X.lnk". null = nao instalado.
    static string LnkExtra(string id)
    {
        string p = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        foreach (string n in new[] { "Visual Mac - " + id + ".lnk", id + ".lnk" }) if (File.Exists(Path.Combine(p, n))) return Path.Combine(p, n);
        return null;
    }

    // Mesma chave que o Gerenciador de Tarefas usa para desligar um item da inicializacao: o atalho fica.
    const string Aprovados = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";
    static bool NoInicio(string lnk)
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Aprovados))
        {
            byte[] v = k == null ? null : k.GetValue(Path.GetFileName(lnk)) as byte[];
            return v == null || v.Length == 0 || (v[0] & 1) == 0;
        }
    }

    static void PoeNoInicio(string lnk, bool on)
    {
        byte[] v = new byte[12];
        v[0] = (byte)(on ? 2 : 3);
        if (!on) BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(v, 4);
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Aprovados)) k.SetValue(Path.GetFileName(lnk), v, RegistryValueKind.Binary);
    }

    static bool Rodando(string id)
    {
        Process[] l = Process.GetProcessesByName(id);
        foreach (Process p in l) p.Dispose();
        return l.Length > 0;
    }

    static void FechaExtra(Extra x)
    {
        if (!Rodando(x.Id)) return;
        using (Process p = Process.Start(new ProcessStartInfo(Dock.ExeDe(x.Lnk), "--sair") { UseShellExecute = false, CreateNoWindow = true })) p.WaitForExit(2000);
        for (int i = 0; i < 20 && Rodando(x.Id); i++) System.Threading.Thread.Sleep(100);
        if (Rodando(x.Id)) throw new TimeoutException(x.Id + " nao fechou");
    }

    // Direto no exe: logo depois de gravar o .lnk, o shell ainda abre com os argumentos antigos.
    static void AbreExtra(Extra x) { Mac.Abre(Dock.ExeDe(x.Lnk), x.Args); }

    static Func<bool, bool> LigaExtra(Extra x)
    {
        return delegate(bool on)
        {
            return Tenta(delegate
            {
                PoeNoInicio(x.Lnk, on);
                if (!on) FechaExtra(x); else if (!Rodando(x.Id)) AbreExtra(x);
            });
        };
    }

    // Poe ou tira uma opcao dos argumentos, sem mexer nas outras.
    static string ComOpcao(string args, string opcao, bool on)
    {
        List<string> l = new List<string>(args.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        l.RemoveAll(delegate(string s) { return s == opcao; });
        if (on) l.Add(opcao);
        return string.Join(" ", l.ToArray());
    }

    static bool TemOpcao(string args, string opcao) { return Array.IndexOf(args.Split(' '), opcao) >= 0; }

    // Opcao do Bolinhas: fica no atalho. Se estiver aberto, fecha e abre de novo.
    static Func<bool, bool> OpcaoExtra(Extra x, string opcao)
    {
        return delegate(bool on)
        {
            return Tenta(delegate
            {
                x.Args = Dock.ArgsLnk(x.Lnk, ComOpcao(Dock.ArgsLnk(x.Lnk), opcao, on));
                if (Rodando(x.Id)) { FechaExtra(x); AbreExtra(x); }
            });
        };
    }

    static int LeVolume(string exe)
    {
        int n;
        return int.TryParse(Valor(Path.Combine(Path.GetDirectoryName(exe), "config.txt"), "volume"), out n) ? Math.Max(0, Math.Min(100, n)) : 25; // 25 = padrao do SomTeclas
    }

    // Controle deslizante: 'ja' roda a cada passo; 'grava', 300 ms depois do ultimo.
    static FrameworkElement Deslize(int valor, string nome, Action<int> ja, Action<int> grava)
    {
        int ultimo = valor;
        DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        t.Tick += delegate { t.Stop(); Tenta(delegate { grava(ultimo); }); };
        FrameworkElement f = Central.Controlado(valor, nome, delegate(int v) { ultimo = v; if (ja != null) ja(v); t.Stop(); t.Start(); });
        f.Width = 200;
        return f;
    }

    // Estado de fato, lido dos arquivos.
    static Est Le()
    {
        Est e = new Est();
        e.Inicio = File.Exists(LnkInicio(Environment.GetFolderPath(Environment.SpecialFolder.Startup)));
        e.Widgets = Ligado("widgets");
        e.Tecla = LigadoEm(Arq("iniciar.txt"), "tecla");
        e.Esconde = Ligado("esconder-barra"); e.Transp = Ligado("transparencia"); e.Nivel = Nivel();
        foreach (string k in ChavesWidgets) if (!Ligado(k)) e.Nao.Add(k);
        if (!Ligado("video-pausa-bateria")) e.Nao.Add("video-pausa-bateria");
        foreach (string k in Win.AppsTranslucidos) if (!Ligado("transparencia-" + k)) e.Nao.Add("transparencia-" + k);
        foreach (string id in IdsExtras)
            Tenta(delegate
            {
                string lnk = LnkExtra(id);
                if (lnk == null) return;
                e.Extras.Add(new Extra { Id = id, Lnk = lnk, Args = Dock.ArgsLnk(lnk), Ligado = NoInicio(lnk) && Rodando(id) });
                if (id == "SomTeclas") e.Volume = LeVolume(Dock.ExeDe(lnk));
            });
        e.Embutidos = LigadoEm(ArqIcones(), "embutidos");
        e.Itens = Barra.LeItens(Linhas(Arq("barra.txt")));
        string[] fl = Linhas(Arq("fundo.txt"));
        if (fl != null && fl.Length > 0 && fl[0].Trim() != "") Tenta(delegate { e.Video = Path.GetFileName(fl[0].Trim().Trim('"')); }); // aspas valem no fundo.txt
        foreach (string a in Dock.FixadosAlvos()) e.Dock.Add(new Dk { Alvo = a, Nome = Dock.Nome(a), Icone = Dock.Ico(a) });
        return e;
    }

    // Dados ficticios para a prova: nada real sai nas imagens.
    static Est Falso()
    {
        Est e = new Est { Inicio = true, Widgets = true, Embutidos = true, Tecla = true, Esconde = true, Transp = true, Nivel = Win.NivelPadrao, Volume = 25, Video = "Praia de exemplo.mp4" };
        e.Nao.Add("transparencia-notas");
        foreach (string id in IdsExtras) e.Extras.Add(new Extra { Id = id, Lnk = "", Args = "--menu-desktop", Ligado = true });
        e.Itens.AddRange(new[] { "nome", "rede", "bateria", "central", "data" });
        e.Dock.Add(new Dk { Alvo = "exemplo-a", Nome = "Editor Exemplo" });
        e.Dock.Add(new Dk { Alvo = "exemplo-b", Nome = "Navegador Exemplo" });
        e.Dock.Add(new Dk { Alvo = "exemplo-c", Nome = "Planilhas Exemplo" });
        return e;
    }

    // ---- controles ----

    // Foco de teclado visivel: aro azul fora do botao.
    static Style EstiloFoco()
    {
        FrameworkElementFactory f = new FrameworkElementFactory(typeof(Border));
        f.SetValue(Border.BorderBrushProperty, Central.Azul);
        f.SetValue(Border.BorderThicknessProperty, new Thickness(2));
        f.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
        f.SetValue(FrameworkElement.MarginProperty, new Thickness(-3));
        Style s = new Style(typeof(Control));
        s.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(Control)) { VisualTree = f }));
        return s;
    }

    static Button Btn(object conteudo, double raio, Brush fundo, Action clique, string nome)
    {
        Button b = Central.Botao(conteudo, raio, fundo, clique, nome);
        b.FocusVisualStyle = Focal;
        return b;
    }

    static Button Pilula(string texto, Action clique, string estilo)
    {
        TextBlock t = Central.Txt(texto, 12.5, FontWeights.Medium);
        if (estilo == "azul") t.Foreground = Brushes.White;
        if (estilo == "vermelho") t.Foreground = Central.Pincel(Vermelho);
        Button b = Btn(t, 8, estilo == "azul" ? (Brush)Central.Azul : Central.Branco(0.7), clique, texto);
        b.Padding = new Thickness(12, 5, 12, 5);
        return b;
    }

    static Button Redondo(string texto, string nome, Action clique)
    {
        Button b = Btn(Central.Txt(texto, 12, FontWeights.SemiBold), 13, Central.Branco(0.7), clique, nome);
        b.Width = 26; b.Height = 26; b.Margin = new Thickness(6, 0, 0, 0);
        return b;
    }

    // Interruptor no estilo do macOS: verde ligado, bolinha branca, 120 ms. 'aplica' devolve se a gravacao deu certo.
    static Button Interruptor(bool ligado, string nome, Func<bool, bool> aplica)
    {
        bool on = ligado;
        SolidColorBrush cor = new SolidColorBrush(on ? Verde : Apagado);
        TranslateTransform tx = new TranslateTransform { X = on ? 16 : 0 };
        Border trilho = new Border { Width = 40, Height = 24, CornerRadius = new CornerRadius(12), Background = cor };
        Border bola = new Border
        {
            Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = Brushes.White, Margin = new Thickness(2, 0, 2, 0),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, RenderTransform = tx,
            Effect = new DropShadowEffect { BlurRadius = 3, ShadowDepth = 1, Direction = 270, Opacity = 0.3 }
        };
        Grid g = new Grid();
        g.Children.Add(trilho); g.Children.Add(bola);
        Button b = Btn(g, 12, null, delegate
        {
            on = !on;
            double x = on ? 16 : 0;
            Color c = on ? Verde : Apagado;
            if (SystemParameters.ClientAreaAnimation)
            {
                tx.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, TimeSpan.FromMilliseconds(120)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
                cor.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(c, TimeSpan.FromMilliseconds(120)));
            }
            else { tx.X = x; cor.Color = c; }
            if (aplica(on)) AtualizaFaixa(); else Redesenha(nome); // falhou: a tela mostra o estado de fato
        }, nome);
        b.Width = 40; b.Height = 24; b.Padding = new Thickness(0);
        b.VerticalAlignment = VerticalAlignment.Center;
        return b;
    }

    // Linha de cartao: titulo (e legenda) a esquerda, controle a direita.
    static Border Fila(string titulo, string sub, FrameworkElement direita)
    {
        if (direita != null) direita.VerticalAlignment = VerticalAlignment.Center;
        StackPanel t = Central.Pilha(2, Central.Txt(titulo, 13, FontWeights.Normal), sub == null ? null : Central.Txt(sub, 11.5, FontWeights.Normal, 0.6));
        return new Border { Padding = new Thickness(0, 10, 0, 10), Child = Central.Linha(null, t, direita) };
    }

    // Cartao com linhas separadas por fio fino.
    static Border Lista(params UIElement[] linhas)
    {
        List<UIElement> l = new List<UIElement>();
        foreach (UIElement x in linhas)
        {
            if (l.Count > 0) l.Add(new Border { Height = 0.6, Background = Central.Preto(0.1) });
            l.Add(x);
        }
        return Central.Cartao(new Thickness(16, 0, 16, 0), Central.Pilha(0, l.ToArray()));
    }

    static UIElement Cabeca(string titulo, string sub)
    {
        return Central.Pilha(3, Central.Txt(titulo, 22, FontWeights.Bold), Central.Txt(sub, 12.5, FontWeights.Normal, 0.6));
    }

    // Faixa de reinicio: so aparece depois de algo que o programa le na partida.
    static Border Faixa()
    {
        TextBlock t = Central.Txt(T("Reinicie o Visual Mac para aplicar", "Restart Visual Mac to apply"), 12.5, FontWeights.Medium);
        t.VerticalAlignment = VerticalAlignment.Center;
        faixa = new Border
        {
            Background = Central.Branco(0.8), CornerRadius = new CornerRadius(12), BorderBrush = Brushes.White, BorderThickness = new Thickness(0.5),
            Padding = new Thickness(14, 8, 8, 8), Margin = new Thickness(28, 0, 28, 20),
            Visibility = precisaReiniciar ? Visibility.Visible : Visibility.Collapsed,
            Child = Central.Linha(null, t, Pilula(T("Reiniciar", "Restart"), delegate { Mac.Reinicia(); }, "azul"))
        };
        return faixa;
    }

    static void AtualizaFaixa()
    {
        if (faixa != null) faixa.Visibility = precisaReiniciar ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---- secoes ----

    static string Rotulo(string id)
    {
        foreach (Secao s in Secoes) if (s.Id == id) return T(s.Pt, s.En);
        return "";
    }

    static string RotuloBarra(string k)
    {
        switch (k)
        {
            case "nome": return T("Nome do programa", "Program name");
            case "volume": return T("Volume", "Volume");
            case "rede": return T("Rede", "Network");
            case "bateria": return T("Bateria", "Battery");
            case "central": return T("Central de controle", "Control Center");
            default: return T("Data e hora", "Date and time");
        }
    }

    // Gravacoes das chaves: cada uma marca a necessidade de reiniciar quando ocorre.
    static Func<bool, bool> Chave(string arq, string chave)
    {
        return delegate(bool on)
        {
            return Marca(Edita(arq, delegate(List<string> l) { return PonChave(l, chave, on ? null : "nao"); }, null));
        };
    }

    // Vale na hora, sem reiniciar.
    static Func<bool, bool> ChaveTransp(string chave) { return ChaveNaHora(chave, Win.RefazTranslucidas); }

    static Func<bool, bool> ChaveNaHora(string chave, Action depois)
    {
        return delegate(bool on)
        {
            if (!Edita(Arq("ajustes.txt"), delegate(List<string> l) { return PonChave(l, chave, on ? null : "nao"); }, null)) return false;
            depois();
            return true;
        };
    }

    static Border FilaChave(Est e, string chave, string titulo, string sub, Func<bool, bool> aplica)
    {
        return Fila(titulo, sub, Interruptor(!e.Nao.Contains(chave), titulo, aplica));
    }

    static string RotuloApp(string k)
    {
        switch (k)
        {
            case "explorador": return T("Explorador de Arquivos", "File Explorer");
            case "calculadora": return T("Calculadora", "Calculator");
            case "notas": return T("Bloco de Notas", "Notepad");
            case "relogio": return T("Rel\u00F3gio", "Clock");
            case "loja": return T("Microsoft Store", "Microsoft Store");
            default: return T("Configura\u00E7\u00F5es", "Settings");
        }
    }

    static Func<bool, bool> Item(string item)
    {
        return delegate(bool on)
        {
            return Marca(Edita(Arq("barra.txt"), delegate(List<string> l) { return Dock.Edita(l, item, on); }, BarraPadrao));
        };
    }

    static Func<bool, bool> Inicializar()
    {
        return delegate(bool on) { return Tenta(delegate { Atalho(Environment.GetFolderPath(Environment.SpecialFolder.Startup), on); }); };
    }

    // Subir, descer e remover: reescreve o dock.txt e relê a tela.
    static void MexeDock(Func<List<string>, List<string>> muda, string foco)
    {
        if (Edita(Arq("dock.txt"), muda, null)) precisaReiniciar = true;
        Redesenha(foco);
    }

    static Border LinhaDock(Est e, int i)
    {
        Dk d = e.Dock[i];
        string antes = i > 0 ? e.Dock[i - 1].Alvo : null, depois = i + 1 < e.Dock.Count ? e.Dock[i + 1].Alvo : null;
        FrameworkElement icone = d.Icone != null ? (FrameworkElement)new Image { Source = d.Icone, Width = 30, Height = 30 } : new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(7), Background = Central.Preto(0.1) };
        if (d.Icone != null) AutomationProperties.SetName(icone, d.Nome);
        TextBlock nome = Central.Txt(d.Nome, 13, FontWeights.Normal);
        nome.Margin = new Thickness(10, 0, 0, 0); nome.VerticalAlignment = VerticalAlignment.Center;
        string subir = T("Subir ", "Move up ") + d.Nome, descer = T("Descer ", "Move down ") + d.Nome;
        Button bs = Redondo("\u2191", subir, delegate { MexeDock(delegate(List<string> l) { return Dock.Reordena(l, d.Alvo, antes); }, subir); });
        Button bd = Redondo("\u2193", descer, delegate { MexeDock(delegate(List<string> l) { return Dock.Reordena(l, d.Alvo, depois); }, descer); });
        Button br = Redondo("\u00D7", T("Remover ", "Remove ") + d.Nome, delegate { MexeDock(delegate(List<string> l) { return Dock.Edita(l, d.Alvo, false); }, null); });
        bs.IsEnabled = antes != null; bd.IsEnabled = depois != null;
        StackPanel botoes = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        botoes.Children.Add(bs); botoes.Children.Add(bd); botoes.Children.Add(br);
        return new Border { Padding = new Thickness(0, 8, 0, 8), Child = Central.Linha(icone, nome, botoes) };
    }

    static string RotuloEscolher() { return T("Escolher v\u00EDdeo\u2026", "Choose video\u2026"); }

    static UIElement Corpo(Est e)
    {
        List<UIElement> b = new List<UIElement>();
        if (secao == "geral")
        {
            b.Add(Cabeca(T("Geral", "General"), T("Como o Visual Mac come\u00E7a e o que aparece na \u00E1rea de trabalho", "How Visual Mac starts and what shows on the desktop")));
            b.Add(Lista(
                Fila(T("Abrir junto com o Windows", "Open at sign-in"), T("Inicia o Visual Mac quando voc\u00EA entra no Windows", "Starts Visual Mac when you sign in to Windows"),
                    Interruptor(e.Inicio, T("Abrir junto com o Windows", "Open at sign-in"), Inicializar())),
                Fila(T("Esconder a barra de tarefas do Windows", "Hide the Windows taskbar"), T("Desligado, ela aparece junto com o dock", "Off: it shows along with the dock"),
                    Interruptor(e.Esconde, T("Esconder a barra de tarefas do Windows", "Hide the Windows taskbar"), Chave(Arq("ajustes.txt"), "esconder-barra")))));
        }
        else if (secao == "janelas")
        {
            string liga = T("Janelas transl\u00FAcidas", "See-through windows"), forca = T("For\u00E7a da transpar\u00EAncia", "Transparency level");
            b.Add(Cabeca(T("Janelas", "Windows"), T("Transpar\u00EAncia nos apps do Windows, com o texto junto", "Transparency in Windows apps, text included")));
            b.Add(Lista(
                Fila(liga, T("Desligado, todas voltam ao normal na hora", "Off: all go back to normal right away"), Interruptor(e.Transp, liga, ChaveTransp("transparencia"))),
                Fila(forca, null, Deslize(e.Nivel, forca, Win.MudaNivel, delegate(int v)
                {
                    Edita(Arq("ajustes.txt"), delegate(List<string> l) { return PonChave(l, "transparencia-nivel", v.ToString(CultureInfo.InvariantCulture)); }, null);
                    Win.MudaNivel(v); // um app ligado nesse meio tempo releu o nivel antigo
                }))));
            List<UIElement> linhas = new List<UIElement>();
            foreach (string k in Win.AppsTranslucidos) linhas.Add(FilaChave(e, "transparencia-" + k, RotuloApp(k), null, ChaveTransp("transparencia-" + k)));
            b.Add(Lista(linhas.ToArray()));
        }
        else if (secao == "widgets")
        {
            string todos = T("Widgets na \u00E1rea de trabalho", "Desktop widgets"), repor = T("Voltar ao lugar", "Reset");
            b.Add(Cabeca("Widgets", T("O que aparece na \u00E1rea de trabalho, atr\u00E1s das janelas", "What shows on the desktop, behind the windows")));
            b.Add(Lista(Fila(todos, T("Desligado, esconde todos", "Off: hides all of them"), Interruptor(e.Widgets, todos, Chave(Arq("ajustes.txt"), "widgets")))));
            b.Add(Lista(
                FilaChave(e, "widget-calendario", T("Calend\u00E1rio", "Calendar"), T("Hora, m\u00EAs e pr\u00F3ximos eventos; um clique abre a agenda", "Time, month and next events; a click opens the agenda"), Chave(Arq("ajustes.txt"), "widget-calendario")),
                FilaChave(e, "widget-limites", T("Limites do Claude", "Claude limits"), null, Chave(Arq("ajustes.txt"), "widget-limites")),
                FilaChave(e, "widget-consumo", T("Consumo", "Usage"), T("CPU, GPU, mem\u00F3ria e temperatura", "CPU, GPU, memory and temperature"), Chave(Arq("ajustes.txt"), "widget-consumo"))));
            b.Add(Lista(Fila(T("Posi\u00E7\u00E3o dos widgets", "Widget positions"), T("Volta cada um ao canto de origem", "Puts each one back in its original corner"), Pilula(repor, delegate
            {
                Marca(Tenta(delegate { foreach (string n in new[] { "calendario", "limites", "consumo" }) File.Delete(Arq(n + ".txt")); }));
                Redesenha(repor);
            }, ""))));
        }
        else if (secao == "extras")
        {
            b.Add(Cabeca(T("Programas", "Add-ons"), T("Abrem junto com o Windows; desligar tamb\u00E9m fecha na hora", "They open at sign-in; turning one off also closes it now")));
            if (e.Extras.Count == 0) b.Add(Lista(Fila(T("Nenhum instalado", "None installed"), T("O INSTALAR.cmd do projeto instala cada um", "The project's INSTALAR.cmd installs each one"), null)));
            foreach (Extra y in e.Extras)
            {
                Extra x = y;
                string nome = x.Id == "Bolinhas" ? T("Bolinhas nas janelas", "Window buttons") : x.Id == "Gestos" ? T("Gestos no touchpad", "Touchpad gestures") : T("Som de teclas", "Typing sounds");
                List<UIElement> linhas = new List<UIElement> { Fila(nome, null, Interruptor(x.Ligado, nome, LigaExtra(x))) };
                if (x.Id == "Bolinhas")
                {
                    string anim = T("Animar sempre", "Always animate"), menu = T("Bot\u00E3o direito na \u00E1rea de trabalho", "Desktop right-click menu");
                    linhas.Add(Fila(anim, T("Mesmo com os efeitos de anima\u00E7\u00E3o do Windows desligados", "Even with Windows animation effects off"), Interruptor(TemOpcao(x.Args, "--animar"), anim, OpcaoExtra(x, "--animar"))));
                    linhas.Add(Fila(menu, T("Desligado, o menu do Windows n\u00E3o abre ali", "Off: the Windows menu does not open there"), Interruptor(TemOpcao(x.Args, "--menu-desktop"), menu, OpcaoExtra(x, "--menu-desktop"))));
                }
                if (x.Id == "SomTeclas")
                    linhas.Add(Fila(T("Volume das teclas", "Typing volume"), null, Deslize(e.Volume, T("Volume das teclas", "Typing volume"), null, delegate(int v)
                    {
                        Process.Start(new ProcessStartInfo(Dock.ExeDe(x.Lnk), "--volume " + v) { UseShellExecute = false, CreateNoWindow = true }).Dispose();
                    })));
                b.Add(Lista(linhas.ToArray()));
            }
        }
        else if (secao == "barra")
        {
            b.Add(Cabeca(T("Barra", "Menu bar"), T("Escolha o que aparece na barra de cima", "Choose what shows on the top bar")));
            List<UIElement> linhas = new List<UIElement>();
            foreach (string k in ChavesBarra)
                linhas.Add(Fila(RotuloBarra(k), null, Interruptor(e.Itens.Contains(k), RotuloBarra(k), Item(k))));
            b.Add(Lista(linhas.ToArray()));
        }
        else if (secao == "dock")
        {
            b.Add(Cabeca(T("Dock", "Dock"), T("Programas fixados, na ordem da tela", "Pinned programs, in on-screen order")));
            if (e.Dock.Count == 0) b.Add(Lista(Fila(T("Nenhum programa fixado", "No pinned programs"), null, null)));
            else
            {
                List<UIElement> linhas = new List<UIElement>();
                for (int i = 0; i < e.Dock.Count; i++) linhas.Add(LinhaDock(e, i));
                b.Add(Lista(linhas.ToArray()));
            }
        }
        else if (secao == "icones")
        {
            b.Add(Cabeca(T("\u00CDcones", "Icons"), T("\u00CDcones pr\u00F3prios do Visual Mac para os apps do Windows", "Visual Mac icons for Windows apps")));
            b.Add(Lista(Fila(T("Usar os \u00EDcones do Visual Mac nos apps do Windows", "Use Visual Mac icons in Windows apps"),
                T("Desligado, volta aos \u00EDcones do Windows", "Off: back to the Windows icons"),
                Interruptor(e.Embutidos, T("Usar os \u00EDcones do Visual Mac nos apps do Windows", "Use Visual Mac icons in Windows apps"), Chave(ArqIcones(), "embutidos")))));
            b.Add(Central.Txt(T("Pr\u00E9via", "Preview"), 12, FontWeights.SemiBold, 0.6));
            WrapPanel previa = new WrapPanel();
            foreach (string n in NomesEmbutidos)
            {
                Image im = new Image { Source = Dock.Embutida(n), Width = 36, Height = 36, Margin = new Thickness(7, 6, 7, 6) };
                AutomationProperties.SetName(im, n);
                previa.Children.Add(im);
            }
            b.Add(Central.Cartao(new Thickness(12, 4, 12, 4), previa));
            b.Add(Lista(Fila(T("Trocar um \u00EDcone", "Replace an icon"), T("Escreva chave=arquivo.png em icones.txt", "Write key=file.png in icones.txt"),
                Pilula(T("Abrir a pasta de \u00EDcones", "Open icons folder"), delegate { Tenta(delegate { Directory.CreateDirectory(Path.Combine(Mac.Dados, "icones")); Mac.Abre(Path.Combine(Mac.Dados, "icones")); }); }, ""))));
        }
        else if (secao == "fundo")
        {
            b.Add(Cabeca(T("Fundo", "Wallpaper"), T("Um v\u00EDdeo atr\u00E1s da \u00E1rea de trabalho", "A video behind the desktop")));
            string escolher = RotuloEscolher(), tirar = T("Tirar", "Remove");
            Button tira = Pilula(tirar, delegate { Fundo.Tira(); Redesenha(tirar); }, "");
            tira.IsEnabled = e.Video != null;
            StackPanel bs = new StackPanel { Orientation = Orientation.Horizontal };
            bs.Children.Add(Pilula(escolher, delegate { Fundo.Escolhe(); Redesenha(escolher); }, ""));
            tira.Margin = new Thickness(8, 0, 0, 0);
            bs.Children.Add(tira);
            b.Add(Lista(Fila(T("V\u00EDdeo atual", "Current video"), e.Video ?? T("Nenhum v\u00EDdeo", "No video"), bs),
                FilaChave(e, "video-pausa-bateria", T("Pausar na bateria", "Pause on battery"), T("Fora da tomada, o v\u00EDdeo para num quadro", "Unplugged, the video stops on one frame"), ChaveNaHora("video-pausa-bateria", Fundo.LeBateria))));
            b.Add(Central.Txt(T("Um v\u00EDdeo do tamanho da tela usa menos mem\u00F3ria.", "A video the size of your screen uses less memory."), 12, FontWeights.Normal, 0.6));
        }
        else if (secao == "iniciar")
        {
            b.Add(Cabeca(T("Menu Iniciar", "Start menu"), T("O menu do Visual Mac que abre com a tecla Windows", "The Visual Mac menu that opens with the Windows key")));
            b.Add(Lista(Fila(T("Abrir com a tecla Windows", "Open with the Windows key"), T("Desligado, a tecla Windows abre o Iniciar original", "Off: the Windows key opens the original Start menu"),
                Interruptor(e.Tecla, T("Abrir com a tecla Windows", "Open with the Windows key"), Chave(Arq("iniciar.txt"), "tecla")))));
        }
        else
        {
            b.Add(Cabeca(T("Sobre", "About"), T("Vers\u00E3o e links do programa", "Version and program links")));
            b.Add(Lista(
                Fila("Visual Mac", T("Vers\u00E3o ", "Version ") + Mac.Versao, null),
                Fila(T("Projeto", "Project"), Projeto, Pilula(T("Abrir no navegador", "Open in browser"), delegate { Mac.Abre(Projeto); }, ""))));
            b.Add(Lista(
                Fila(T("Pasta de dados", "Data folder"), T("Configura\u00E7\u00F5es, logs e listas ficam nela", "Settings, logs and lists live there"),
                    Pilula(T("Abrir a pasta de dados", "Open data folder"), delegate { Tenta(delegate { Directory.CreateDirectory(Mac.Dados); Mac.Abre(Mac.Dados); }); }, "")),
                Fila(T("Sair", "Quit"), T("Fecha o Visual Mac e devolve a barra de tarefas", "Closes Visual Mac and gives back the taskbar"),
                    Pilula(T("Sair do Visual Mac", "Quit Visual Mac"), delegate { Application.Current.Shutdown(); }, "vermelho"))));
        }
        return Central.Pilha(16, b.ToArray());
    }

    static FrameworkElement Monta(Est e)
    {
        DockPanel tudo = new DockPanel { Clip = new RectangleGeometry(new Rect(0, 0, W, H), 16, 16) }; // cantos da janela cortam a lateral

        // topo: arrasta a janela; o botao vermelho fecha, como no macOS
        Grid topo = new Grid { Height = 44, Background = Brushes.Transparent };
        topo.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs m)
        {
            Window w = Window.GetWindow(topo);
            if (w != null && m.ClickCount == 1) w.DragMove();
        };
        TextBlock titulo = Central.Txt(T("Ajustes do Visual Mac", "Visual Mac Settings"), 13, FontWeights.SemiBold, 0.75);
        titulo.HorizontalAlignment = HorizontalAlignment.Center; titulo.VerticalAlignment = VerticalAlignment.Center;
        Button vermelho = Btn(null, 6, Central.Pincel(Color.FromRgb(0xFF, 0x5F, 0x57)), Fecha, T("Fechar", "Close"));
        vermelho.Width = 12; vermelho.Height = 12; vermelho.HorizontalAlignment = HorizontalAlignment.Left; vermelho.Margin = new Thickness(14, 0, 0, 0);
        topo.Children.Add(titulo); topo.Children.Add(vermelho);
        DockPanel.SetDock(topo, System.Windows.Controls.Dock.Top);

        // lateral com as secoes; setas para cima e para baixo trocam
        StackPanel lista = new StackPanel { Margin = new Thickness(12, 2, 12, 12) };
        lista.PreviewKeyDown += delegate(object s, KeyEventArgs k)
        {
            int passo = k.Key == Key.Down ? 1 : k.Key == Key.Up ? -1 : 0;
            if (passo == 0) return;
            k.Handled = true;
            Vai(Secoes[(Indice() + passo + Secoes.Length) % Secoes.Length].Id);
        };
        foreach (Secao x in Secoes)
        {
            Secao y = x;
            bool sel = y.Id == secao;
            Border quad = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(7), Background = Central.Pincel(y.Cor), Margin = new Thickness(0, 0, 9, 0) };
            FrameworkElement ic = Central.Icone(y.Icone, 16, Brushes.White);
            ic.HorizontalAlignment = HorizontalAlignment.Center; ic.VerticalAlignment = VerticalAlignment.Center;
            quad.Child = ic;
            TextBlock nome = Central.Txt(T(y.Pt, y.En), 13, sel ? FontWeights.SemiBold : FontWeights.Normal);
            nome.VerticalAlignment = VerticalAlignment.Center;
            if (sel) nome.Foreground = Brushes.White;
            StackPanel c = new StackPanel { Orientation = Orientation.Horizontal, Children = { quad, nome } };
            Button b = Btn(c, 8, sel ? (Brush)Central.Azul : null, delegate { Vai(y.Id); }, T(y.Pt, y.En));
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Padding = new Thickness(6, 5, 8, 5); b.Margin = new Thickness(0, 0, 0, 3);
            lista.Children.Add(b);
        }
        Border lateral = new Border { Width = Lateral, Background = Central.Branco(0.15), BorderBrush = Central.Preto(0.08), BorderThickness = new Thickness(0, 0, 1, 0), Child = lista };
        DockPanel.SetDock(lateral, System.Windows.Controls.Dock.Left);

        // conteudo: cartoes; faixa de reinicio embaixo
        DockPanel dir = new DockPanel();
        Border f = Faixa();
        DockPanel.SetDock(f, System.Windows.Controls.Dock.Bottom);
        dir.Children.Add(f);
        ScrollViewer rola = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false, Content = Corpo(e) };
        dir.Children.Add(new Border { Padding = new Thickness(28, 24, 28, 0), Child = rola });

        tudo.Children.Add(topo); tudo.Children.Add(lateral); tudo.Children.Add(dir);
        return tudo;
    }

    static int Indice()
    {
        for (int i = 0; i < Secoes.Length; i++) if (Secoes[i].Id == secao) return i;
        return 0;
    }

    static void Vai(string id)
    {
        secao = id;
        Redesenha(Rotulo(id));
    }

    // Refaz a tela com o estado de fato e devolve o foco ao controle de nome 'foco' (se ainda existir).
    static void Redesenha(string foco)
    {
        if (janela == null) return;
        raiz.Child = Monta(Le());
        if (foco == null) return;
        raiz.UpdateLayout();
        Button b = Acha(raiz, foco);
        if (b != null) b.Focus();
    }

    static Button Acha(DependencyObject d, string nome)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            DependencyObject c = VisualTreeHelper.GetChild(d, i);
            Button b = c as Button;
            if (b != null && AutomationProperties.GetName(b) == nome) return b;
            b = Acha(c, nome);
            if (b != null) return b;
        }
        return null;
    }

    // ---- janela ----

    public static void Alterna()
    {
        if (janela != null) { Win.Traz(new WindowInteropHelper(janela).Handle); return; } // pode estar atras de outra
        secao = "geral";
        raiz = Central.Moldura();
        Window w = new Window
        {
            Width = W, Height = H, Content = raiz, Title = T("Ajustes do Visual Mac", "Visual Mac Settings"),
            Left = (SystemParameters.PrimaryScreenWidth - W) / 2, Top = (SystemParameters.PrimaryScreenHeight - H) / 2
        };
        Central.Vidro(w, raiz, 16, Color.FromArgb(222, 246, 248, 252));
        w.ShowInTaskbar = true; // janela normal: aparece no Alt+Tab; nao fecha ao perder o foco
        w.PreviewKeyDown += delegate(object s, KeyEventArgs k) { if (k.Key == Key.Escape) { Fecha(); k.Handled = true; } };
        w.Closed += delegate { janela = null; raiz = null; faixa = null; };
        janela = w;
        try { Redesenha(null); }
        catch (Exception ex) { Mac.Log("ajustes: " + ex.Message); janela = null; raiz = null; faixa = null; return; } // ex.: dock.txt bloqueado; sem limpar, Ajustes nao reabre
        w.Show(); w.Activate(); Win.Traz(new WindowInteropHelper(w).Handle);
    }

    static void Fecha()
    {
        Window w = janela;
        if (w == null) return;
        janela = null;
        w.Close();
    }

    // ---- testes e prova ----

    public static void Teste()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "ajustes-teste-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try
        {
            string ic = Path.Combine(tmp, "icones.txt");
            string[] orig = { "# comentario", "chrome.exe=chrome.png" };
            File.WriteAllLines(ic, orig);
            Edita(ic, delegate(List<string> l) { return PonChave(l, "embutidos", "nao"); }, null);
            string[] off = Linhas(ic);
            Mac.Confere(off.Length == 3 && off[0] == "# comentario" && off[1] == "chrome.exe=chrome.png" && off[2] == "embutidos=nao" && !LigadoEm(ic, "embutidos"), "icones: desligar mantem comentarios e as outras linhas");
            Edita(ic, delegate(List<string> l) { return PonChave(l, "embutidos", null); }, null);
            Mac.Confere(string.Join("|", Linhas(ic)) == string.Join("|", orig) && LigadoEm(ic, "embutidos"), "icones: ligar de volta volta ao original");
            Mac.Confere(!File.Exists(ic + ".tmp"), "gravacao atomica: nao sobra .tmp");

            string ia = Path.Combine(tmp, "iniciar.txt");
            Edita(ia, delegate(List<string> l) { return PonChave(l, "tecla", "nao"); }, null);
            Mac.Confere(File.Exists(ia) && !LigadoEm(ia, "tecla"), "arquivo inexistente: desligar cria o arquivo");
            Edita(ia, delegate(List<string> l) { return PonChave(l, "tecla", null); }, null);
            Mac.Confere(File.Exists(ia) && LigadoEm(ia, "tecla") && Linhas(ia).Length == 0, "arquivo inexistente: ligar de volta deixa o arquivo vazio");

            string ib = Path.Combine(tmp, "barra.txt");
            Edita(ib, delegate(List<string> l) { return Dock.Edita(l, "data", true); }, BarraPadrao);
            List<string> itens = Barra.LeItens(Linhas(ib));
            Mac.Confere(itens.Contains("data") && itens.Contains("bateria") && itens.Contains("central"), "barra: ligar acrescenta e mantem o padrao");
            Edita(ib, delegate(List<string> l) { return Dock.Edita(l, "bateria", false); }, BarraPadrao);
            itens = Barra.LeItens(Linhas(ib));
            Mac.Confere(!itens.Contains("bateria") && itens.Contains("data") && itens.Contains("central"), "barra: desligar tira so o item");

            List<string> dk = Dock.Edita(new List<string> { "# dock", "a.exe" }, "b.exe", true);
            Mac.Confere(string.Join("|", dk) == "# dock|a.exe|b.exe", "dock: fixar acrescenta e mantem o comentario");
            dk = Dock.Edita(dk, "a.exe", false);
            Mac.Confere(string.Join("|", dk) == "# dock|b.exe", "dock: remover mantem o comentario");
            List<string> re = Dock.Reordena(new List<string> { "# dock", "a.exe", "b.exe" }, "b.exe", "a.exe");
            Mac.Confere(string.Join("|", re) == "# dock|b.exe|a.exe", "dock: subir troca de lugar");

            Mac.Confere(ComOpcao("--animar --menu-desktop", "--animar", false) == "--menu-desktop" && ComOpcao("--menu-desktop", "--animar", true) == "--menu-desktop --animar" && ComOpcao("--animar", "--animar", true) == "--animar", "opcao do atalho: poe e tira sem mexer nas outras");
            Mac.Confere(Win.Alfa(0) == 255 && Win.Alfa(Win.NivelPadrao) == 210 && Win.Alfa(100) == 100 && Win.Alfa(999) == 100, "transparencia: nivel vira opacidade, com piso legivel");

            string pi = Path.Combine(tmp, "Inicializar");
            Directory.CreateDirectory(pi);
            Atalho(pi, true);
            Mac.Confere(File.Exists(LnkInicio(pi)), "atalho de inicio: cria");
            Dock.ArgsLnk(LnkInicio(pi), "--um --dois");
            Mac.Confere(Dock.ArgsLnk(LnkInicio(pi)) == "--um --dois", "atalho: grava e le os argumentos");
            Atalho(pi, false);
            Mac.Confere(!File.Exists(LnkInicio(pi)), "atalho de inicio: apaga so o seu");
        }
        finally { Directory.Delete(tmp, true); }
    }

    public static void Prova(string pasta)
    {
        Est e = Falso();
        Pinta(pasta, "geral", "ajustes-geral.png", false, e);
        Pinta(pasta, "janelas", "ajustes-janelas.png", false, e);
        Pinta(pasta, "widgets", "ajustes-widgets.png", true, e);
        Pinta(pasta, "extras", "ajustes-extras.png", false, e);
        Pinta(pasta, "barra", "ajustes-barra.png", true, e);
        Pinta(pasta, "dock", "ajustes-dock.png", true, e);
        Pinta(pasta, "icones", "ajustes-icones.png", true, e);
        Pinta(pasta, "fundo", "ajustes-fundo.png", false, e);
        precisaReiniciar = false; secao = "geral";
    }

    // A janela como ela aparece (sem o desfoque, que so existe na janela de verdade), a 120 dpi.
    static void Pinta(string pasta, string sec, string arquivo, bool reinicio, Est e)
    {
        secao = sec; precisaReiniciar = reinicio;
        Border b = Central.Moldura();
        b.Width = W; b.Height = H; b.CornerRadius = new CornerRadius(16);
        b.Background = Central.Pincel(Color.FromArgb(222, 246, 248, 252));
        b.Child = Monta(e);
        Central.SobreFundo(b, Path.Combine(pasta, arquivo));
    }
}
