using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

// Menu Iniciar proprio. Substitui o do Windows: o botao da barra e a tecla Windows sozinha abrem este.
// Fixados em %LOCALAPPDATA%\VisualMac\iniciar.txt (nome=alvo). tecla=nao desliga a tecla Windows.
static class Iniciar
{
    const double Largura = 640, Base = 100; // a base da janela fica Base px acima da borda de baixo da tela
    static readonly bool Pt = CultureInfo.CurrentUICulture.Name.StartsWith("pt", StringComparison.OrdinalIgnoreCase);
    static string T(string pt, string en) { return Pt ? pt : en; }
    static readonly string Arquivo = Path.Combine(Mac.Dados, "iniciar.txt");
    static readonly string PastaRecentes = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Recent");

    // barra de rolagem fina, cinza translucida (como o Dock.Claro: estilo por XAML)
    static readonly ResourceDictionary BarraFina = (ResourceDictionary)XamlReader.Parse(
        @"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
  <Style TargetType='ScrollBar'><Setter Property='MinWidth' Value='6'/>
    <Setter Property='Width' Value='6'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ScrollBar'>
        <Track Name='PART_Track' IsDirectionReversed='True'>
          <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton>
          <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton>
          <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border CornerRadius='3' Background='#66000000'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        </Track>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
</ResourceDictionary>");

    sealed class App { public string Nome, Id; }
    sealed class Fixo { public string Nome, Alvo; }
    sealed class Recente { public string Nome, Alvo; }

    static List<App> apps;                    // null ate a primeira leitura
    static DateTime appsLidos;
    static bool lendoApps, lendoRecentes;
    static List<string> linhas = new List<string>();
    static List<Fixo> fixos = new List<Fixo>();
    static List<Recente> recentes = new List<Recente>();
    static bool recentesOff;
    static string nomeConta = Environment.UserName;
    static ImageSource foto;
    static readonly Dictionary<string, ImageSource> cache = new Dictionary<string, ImageSource>();
    static readonly object trava = new object();
    static Dispatcher disp;
    static bool sincrono;                     // --prova: desenha sem esperar o fundo

    static Window janela;
    static DateTime fechada;
    static Border raiz, camada, balao;
    static TextBox busca;
    static TextBlock dica;
    static Border caixa;
    static ScrollViewer rolagem;
    static TranslateTransform desloca;
    static ContentControl corpo, rodape;
    static bool todos, energia, menuAberto;
    static int sel;
    static DateTime? reiniciarPend, desligarPend;

    // ---- funcoes puras (Teste confere) ----

    // Minusculas e sem acento: "Cafe" casa com "Caf\u00E9".
    static string Norm(string s)
    {
        StringBuilder b = new StringBuilder();
        foreach (char c in s.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(char.ToLowerInvariant(c));
        return b.ToString();
    }

    // 0 comeca com o termo, 1 alguma palavra comeca com ele, 2 contem, -1 nao casa. t ja normalizado.
    static int Posto(string nome, string t)
    {
        string n = Norm(nome);
        if (n.StartsWith(t, StringComparison.Ordinal)) return 0;
        for (int i = 1; i < n.Length; i++)
            if (!char.IsLetterOrDigit(n[i - 1]) && char.IsLetterOrDigit(n[i]) && i + t.Length <= n.Length && string.CompareOrdinal(n, i, t, 0, t.Length) == 0) return 1;
        return n.IndexOf(t, StringComparison.Ordinal) >= 0 ? 2 : -1;
    }

    // Resultados: melhor posto primeiro, depois nome. No maximo 8.
    static List<App> Filtra(IList<App> lista, string termo)
    {
        List<App> r = new List<App>();
        string t = Norm(termo.Trim());
        if (t.Length == 0) return r;
        List<KeyValuePair<int, App>> c = new List<KeyValuePair<int, App>>();
        foreach (App a in lista) { int p = Posto(a.Nome, t); if (p >= 0) c.Add(new KeyValuePair<int, App>(p, a)); }
        c.Sort(delegate(KeyValuePair<int, App> x, KeyValuePair<int, App> y)
        {
            int k = x.Key.CompareTo(y.Key);
            return k != 0 ? k : string.CompareOrdinal(Norm(x.Value.Nome), Norm(y.Value.Nome));
        });
        for (int i = 0; i < c.Count && i < 8; i++) r.Add(c[i].Value);
        return r;
    }

    // Uma linha do iniciar.txt; null se for comentario, linha ruim, tecla=... ou vazia.
    static Fixo Um(string l)
    {
        string s = l.Trim();
        int i = s.IndexOf('=');
        if (s.StartsWith("#", StringComparison.Ordinal) || i <= 0 || Tecla(s, i)) return null;
        return new Fixo { Nome = s.Substring(0, i).Trim(), Alvo = s.Substring(i + 1).Trim() };
    }

    static List<Fixo> Le(IList<string> ls)
    {
        List<Fixo> r = new List<Fixo>();
        foreach (string l in ls) { Fixo f = Um(l); if (f != null) r.Add(f); }
        return r;
    }

    // Tira o fixado com este alvo; as outras linhas (comentarios, tecla=nao) seguem iguais.
    static List<string> Tira(IList<string> ls, string alvo)
    {
        List<string> r = new List<string>();
        foreach (string l in ls) { Fixo f = Um(l); if (f == null || !string.Equals(f.Alvo, alvo, StringComparison.OrdinalIgnoreCase)) r.Add(l); }
        return r;
    }

    // O primeiro '=' separa e '#' abre comentario: fora do nome.
    static string Limpo(string nome) { return nome.Replace('=', '-').TrimStart('#', ' '); }

    static List<string> Muda(IList<string> ls, string nome, string alvo)
    {
        List<string> r = new List<string>(ls);
        r.Add(Limpo(nome) + "=" + alvo);
        return r;
    }

    static bool Tecla(string l, int igual) { return l.Substring(0, igual).Trim().Equals("tecla", StringComparison.OrdinalIgnoreCase); }

    static bool TeclaLigada(IList<string> ls)
    {
        foreach (string l in ls)
        {
            int i = l.IndexOf('=');
            if (i > 0 && Tecla(l, i) && l.Substring(i + 1).Trim() == "nao") return false;
        }
        return true;
    }

    // Fixados do Export-StartLayout: desktopAppLink (.lnk, com variaveis de ambiente) ou packagedAppId (so se o app ainda existe).
    static List<Fixo> LeLayout(string json, IList<App> lista)
    {
        List<Fixo> r = new List<Fixo>();
        IDictionary<string, object> raizJson = new JavaScriptSerializer().DeserializeObject(json) as IDictionary<string, object>;
        object v;
        if (raizJson == null || !raizJson.TryGetValue("pinnedList", out v)) return r;
        System.Collections.IEnumerable itens = v as System.Collections.IEnumerable;
        if (itens == null) return r;
        foreach (object o in itens)
        {
            IDictionary<string, object> it = o as IDictionary<string, object>;
            if (it == null) continue;
            object link, pacote;
            if (it.TryGetValue("desktopAppLink", out link) && link is string)
            {
                string alvo = Environment.ExpandEnvironmentVariables((string)link);
                r.Add(new Fixo { Nome = File.Exists(alvo) ? Win.Nome(alvo) : Path.GetFileNameWithoutExtension(alvo), Alvo = alvo }); // nome no idioma do Windows
            }
            else if ((it.TryGetValue("packagedAppId", out pacote) || it.TryGetValue("desktopAppId", out pacote)) && pacote is string) // desktopAppId e um AUMID: mesmo tratamento
            {
                foreach (App a in lista)
                    if (string.Equals(a.Id, (string)pacote, StringComparison.OrdinalIgnoreCase)) { r.Add(new Fixo { Nome = a.Nome, Alvo = a.Id }); break; }
            }
        }
        return r;
    }

    static bool Tem(IList<App> lista, string id)
    {
        foreach (App a in lista) if (string.Equals(a.Id, id, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    // Quando nao ha exportacao: Explorador, Configuracoes, Calculadora e Bloco de Notas, os que existirem.
    static List<Fixo> Padroes(IList<App> lista)
    {
        List<Fixo> r = new List<Fixo>();
        string sr = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\Windows";
        string exp = Path.Combine(sr, "explorer.exe"), bloco = Path.Combine(sr, @"System32\notepad.exe");
        const string config = "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel";
        const string calc = "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App";
        if (File.Exists(exp)) r.Add(new Fixo { Nome = T("Explorador", "File Explorer"), Alvo = exp });
        if (Tem(lista, config)) r.Add(new Fixo { Nome = T("Configura\u00E7\u00F5es", "Settings"), Alvo = config });
        if (Tem(lista, calc)) r.Add(new Fixo { Nome = T("Calculadora", "Calculator"), Alvo = calc });
        if (File.Exists(bloco)) r.Add(new Fixo { Nome = T("Bloco de Notas", "Notepad"), Alvo = bloco });
        return r;
    }

    // ---- arquivos ----
    // null = o arquivo existe mas nao deu para ler: nesse caso ninguem regrava por cima.
    static List<string> LeLinhas()
    {
        try { if (File.Exists(Arquivo)) return new List<string>(File.ReadAllLines(Arquivo, Encoding.UTF8)); }
        catch (Exception) { Mac.Log("iniciar.txt: falhou ao ler"); return null; }
        return new List<string>();
    }

    // Grava ao lado e troca: queda de energia no meio nao corta o iniciar.txt.
    static void Grava(List<string> ls)
    {
        lock (trava)
        {
            string tmp = Arquivo + ".tmp";
            File.WriteAllLines(tmp, ls.ToArray());
            if (File.Exists(Arquivo)) File.Replace(tmp, Arquivo, null); else File.Move(tmp, Arquivo);
        }
    }

    static void Rele() { List<string> l = LeLinhas(); if (l != null) { linhas = l; fixos = Le(l); } }

    // Edita sempre o que esta no disco: os Ajustes tambem gravam neste arquivo.
    static void Edita(Func<List<string>, List<string>> muda)
    {
        List<string> l = LeLinhas();
        if (l == null) return;
        try { Grava(muda(l)); }
        catch (Exception) { Mac.Log("iniciar.txt: falhou ao gravar"); }
        Rele();
    }

    static void Fixa(string nome, string alvo) { Edita(delegate(List<string> l) { return Muda(l, nome, alvo); }); }
    static void Desafixa(string alvo) { Edita(delegate(List<string> l) { return Tira(l, alvo); }); }
    static bool Fixado(string alvo) { foreach (Fixo f in fixos) if (string.Equals(f.Alvo, alvo, StringComparison.OrdinalIgnoreCase)) return true; return false; }
    static bool TemAlvo(IList<Fixo> l, string alvo) { foreach (Fixo f in l) if (string.Equals(f.Alvo, alvo, StringComparison.OrdinalIgnoreCase)) return true; return false; }

    // Export-StartLayout num arquivo temporario, lido e apagado. null se a exportacao falhar.
    static string ExportaJson()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "visualmac-layout-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            // apostrofo no caminho (ex.: O'Brien) quebra o comando: dobra a aspa simples
            Process p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -WindowStyle Hidden -Command \"Export-StartLayout -Path '" + tmp.Replace("'", "''") + "'\"")
                { UseShellExecute = false, CreateNoWindow = true });
            if (p != null) p.WaitForExit(20000);
            if (File.Exists(tmp)) return File.ReadAllText(tmp, Encoding.UTF8);
        }
        catch (Exception) { Mac.Log("fixados do Windows: falhou"); }
        finally { try { File.Delete(tmp); } catch (Exception) { } }
        return null;
    }

    static List<Fixo> ExportaLayout(IList<App> lista)
    {
        string json = ExportaJson();
        return json == null ? null : LeLayout(json, lista);
    }

    // Decide pelo cabecalho: fixar antes do fim da importacao nao impede a copia dos fixados do Windows.
    static bool PrecisaImportar(List<string> ls)
    {
        foreach (string l in ls) if (l.StartsWith(Titulo1)) return false; // ja importado, mesmo que tenham desafixado tudo
        return true;
    }
    const string Titulo1 = "# Fixados do menu Iniciar";

    // Primeira vez (sem o cabecalho de importacao): copia os fixados do Windows, ao fundo. Se falhar, usa os padroes.
    static void Importa(List<App> lista)
    {
        List<string> atual = LeLinhas();
        if (atual == null || !PrecisaImportar(atual)) return;
        List<Fixo> r = ExportaLayout(lista) ?? Padroes(lista);
        List<string> ls = new List<string> { Titulo1 + ": nome=alvo (alvo = id do aplicativo ou caminho de .lnk/arquivo)", "# tecla=nao desliga o menu pela tecla Windows" };
        atual = LeLinhas(); // de novo: a exportacao demora e os Ajustes podem ter gravado nesse meio-tempo
        if (atual == null || !PrecisaImportar(atual)) return;
        List<Fixo> ja = Le(atual);
        foreach (Fixo f in r) if (!TemAlvo(ja, f.Alvo)) ls.Add(Limpo(f.Nome) + "=" + f.Alvo); // ja fixado no iniciar.txt: nao repete
        ls.AddRange(atual);
        Grava(ls);
    }

    // ---- aplicativos (shell:AppsFolder, pelo Shell.Application por reflexao) ----
    static object Chama(object o, string nome, params object[] a)
    {
        return o.GetType().InvokeMember(nome, BindingFlags.InvokeMethod | BindingFlags.GetProperty, null, o, a);
    }

    static List<App> Enumera()
    {
        object shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        object itens = Chama(Chama(shell, "NameSpace", "shell:AppsFolder"), "Items");
        int n = (int)Chama(itens, "Count");
        List<App> r = new List<App>();
        for (int i = 0; i < n; i++)
        {
            object it = Chama(itens, "Item", i);
            string nome = Chama(it, "Name") as string, id = Chama(it, "Path") as string;
            if (!string.IsNullOrEmpty(nome) && !string.IsNullOrEmpty(id)) r.Add(new App { Nome = nome, Id = id });
        }
        r.Sort(delegate(App x, App y) { return string.Compare(x.Nome, y.Nome, StringComparison.CurrentCultureIgnoreCase); });
        return r;
    }

    // Le a lista numa thread STA de fundo (a interface nunca espera). Se ainda nao ha iniciar.txt, importa os fixados.
    static void LeApps()
    {
        if (lendoApps) return;
        lendoApps = true;
        Thread t = new Thread(delegate()
        {
            List<App> l = new List<App>();
            try
            {
                l = Enumera();
                Importa(l);
            }
            catch (Exception) { Mac.Log("aplicativos: falhou"); }
            disp.BeginInvoke((Action)delegate
            {
                if (l.Count > 0) { apps = l; appsLidos = DateTime.Now; } // vazio = falhou: a proxima abertura tenta de novo
                lendoApps = false;
                Rele();
                Desenha();
            });
        });
        t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
    }

    // ---- recentes (.lnk da pasta Recent; sem tocar em destinos de rede) ----
    static void LeRecentesFundo()
    {
        if (lendoRecentes) return;
        lendoRecentes = true;
        Thread t = new Thread(delegate()
        {
            List<Recente> l = new List<Recente>(); bool off = false;
            try
            {
                object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackDocs", null);
                off = v != null && Convert.ToInt32(v) == 0;
                if (!off) l = ListaRecentes();
            }
            catch (Exception) { Mac.Log("recentes: falhou"); } // nomes de arquivo nunca vao para o log
            disp.BeginInvoke((Action)delegate { recentes = l; recentesOff = off; lendoRecentes = false; Desenha(); });
        });
        t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
    }

    static List<Recente> ListaRecentes()
    {
        List<Recente> r = new List<Recente>();
        FileInfo[] arqs = new DirectoryInfo(PastaRecentes).GetFiles("*.lnk");
        Array.Sort(arqs, delegate(FileInfo x, FileInfo y) { return y.LastWriteTime.CompareTo(x.LastWriteTime); });
        object sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        for (int i = 0; i < arqs.Length && i < 40 && r.Count < 4; i++) // ponytail: no maximo 40 atalhos lidos; pasta cheia demoraria
        {
            try
            {
                string alvo = Chama(Chama(sh, "CreateShortcut", arqs[i].FullName), "TargetPath") as string;
                if (string.IsNullOrEmpty(alvo) || alvo.StartsWith(@"\\", StringComparison.Ordinal) || !File.Exists(alvo)) continue; // pasta, rede ou apagado
                r.Add(new Recente { Nome = Path.GetFileNameWithoutExtension(arqs[i].Name), Alvo = alvo });
            }
            catch (Exception) { }
        }
        return r;
    }

    // ---- conta: nome completo e foto (rapido: sem UserPrincipal) ----
    [DllImport("secur32.dll", CharSet = CharSet.Unicode)] static extern byte GetUserNameEx(int formato, StringBuilder s, ref uint n);

    static void LeConta()
    {
        StringBuilder s = new StringBuilder(256); uint n = 256;
        if (GetUserNameEx(3 /*NameDisplay*/, s, ref n) != 0 && s.Length > 0) nomeConta = s.ToString();
        try
        {
            string sid = WindowsIdentity.GetCurrent().User.Value;
            string arq = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\" + sid, "Image96", null) as string;
            if (arq != null && File.Exists(arq))
            {
                BitmapImage b = new BitmapImage();
                b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(arq); b.EndInit(); b.Freeze();
                foto = b;
            }
        }
        catch (Exception) { Mac.Log("conta: falhou"); }
    }

    // ---- icones: Dock.Trocado (proprios), depois o icone do Windows. Carregados ao fundo ----
    // Id com \ e caminho (arquivo ou .lnk): a chave do Dock e o nome do arquivo.
    static string[] Chaves(string alvo)
    {
        if (alvo.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) alvo = Dock.ExeDe(alvo) ?? "";
        return alvo.IndexOf('\\') >= 0 ? new[] { "", Path.GetFileName(alvo) } : new[] { alvo };
    }

    // Caminho que o Windows entende: arquivo que existe fica como esta; o resto e id da pasta de aplicativos.
    static bool Arq(string alvo) { return alvo.IndexOf('\\') >= 0 && (alvo.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || File.Exists(alvo)); }
    static string Shell(string alvo) { return Arq(alvo) ? alvo : "shell:AppsFolder\\" + alvo; }

    static ImageSource Carrega(string alvo, bool log)
    {
        ImageSource s = null;
        try
        {
            // Dock.Trocado usa estado estatico da interface: chamado na thread da janela (so a leitura do icone, sem esperar nada da interface)
            s = (ImageSource)disp.Invoke(new Func<ImageSource>(delegate { return Dock.Trocado(Chaves(alvo)); }));
            if (s == null) s = Win.Icone(Shell(alvo), 48, log);
        }
        catch (Exception) { if (log) Mac.Log("icone: falhou"); }
        return s;
    }

    static void Aplica(Image im, Border ph, ImageSource s)
    {
        im.Source = s;
        ph.Visibility = s == null ? Visibility.Visible : Visibility.Collapsed; // sem icone: quadrado cinza com a inicial
    }

    // Icone de um alvo, ou so o quadrado com a inicial quando alvo e null. O quadrado tem 84% do tamanho: os PNG do projeto tem margem.
    static FrameworkElement Figura(string alvo, double tam, string nome, bool log = true)
    {
        double q = tam * 0.84;
        TextBlock letra = Central.Txt(string.IsNullOrEmpty(nome) ? "?" : nome.Substring(0, 1).ToUpperInvariant(), q * 0.45, FontWeights.SemiBold, 0.55);
        letra.HorizontalAlignment = HorizontalAlignment.Center; letra.VerticalAlignment = VerticalAlignment.Center; letra.TextAlignment = TextAlignment.Center;
        Border ph = new Border { Width = q, Height = q, CornerRadius = new CornerRadius(q * 0.23), Background = Central.Preto(0.08), Child = letra, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Image im = new Image { Width = tam, Height = tam, Stretch = Stretch.Uniform };
        Grid g = new Grid { Width = tam, Height = tam };
        g.Children.Add(ph); g.Children.Add(im);
        if (alvo == null) return g;
        ImageSource s;
        if (cache.TryGetValue(alvo, out s)) Aplica(im, ph, s);
        else if (sincrono) Aplica(im, ph, Carrega(alvo, log));
        else ThreadPool.QueueUserWorkItem(delegate
        {
            ImageSource x = Carrega(alvo, log);
            disp.BeginInvoke((Action)delegate { if (janela != null && x != null) cache[alvo] = x; Aplica(im, ph, x); });
        });
        return g;
    }

    // Guarda so os icones que nao sao de fixados: os fixados ficam para a proxima abertura.
    static void Esquece()
    {
        foreach (string k in new List<string>(cache.Keys)) if (!Fixado(k)) cache.Remove(k);
    }

    // ---- animacoes curtas (so com ClientAreaAnimation ligado; senao valor direto) ----
    static bool Anima() { return SystemParameters.ClientAreaAnimation; }
    static DoubleAnimation De(double de, double para, int ms)
    {
        return new DoubleAnimation(de, para, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
    }

    static void Escala(ScaleTransform st, double v)
    {
        if (!Anima()) { st.ScaleX = v; st.ScaleY = v; return; }
        st.BeginAnimation(ScaleTransform.ScaleXProperty, De(st.ScaleX, v, 120));
        st.BeginAnimation(ScaleTransform.ScaleYProperty, De(st.ScaleY, v, 120));
    }

    // Abertura: conteudo sobe 12 px e aparece em 160 ms (a janela nao anima).
    static void Entra()
    {
        if (!Anima()) { rolagem.Opacity = 1; desloca.Y = 0; return; }
        rolagem.BeginAnimation(UIElement.OpacityProperty, De(0, 1, 160));
        desloca.BeginAnimation(TranslateTransform.YProperty, De(12, 0, 160));
    }

    // Trocar entre Fixados e Todos: transicao curta de opacidade.
    static void Troca(bool lista)
    {
        todos = lista; sel = 0;
        Desenha(); busca.Focus();
        if (Anima()) rolagem.BeginAnimation(UIElement.OpacityProperty, De(0.4, 1, 120));
    }

    // ---- janela ----
    // Altura pelo conteudo: minimo 420, maximo 760 ou a tela menos o dock. A base fica fixa acima do dock.
    // Durante a busca nao muda (Desenha so chama isto fora da busca).
    static void Dimensiona()
    {
        raiz.Height = double.NaN;
        raiz.Measure(new Size(Largura, double.PositiveInfinity));
        double teto = Math.Min(760, SystemParameters.PrimaryScreenHeight - Base - 42); // 42: nao encosta na barra de cima
        double h = Math.Min(teto, Math.Max(420, raiz.DesiredSize.Height)); // o minimo de 420 nao passa da altura util da tela (150% em 768p)
        raiz.Height = h;
        if (janela != null) { janela.Height = h; janela.Top = SystemParameters.PrimaryScreenHeight - Base - h; }
    }

    public static void Alterna()
    {
        if (janela != null) { Fecha(); return; }
        if ((DateTime.Now - fechada).TotalMilliseconds < 300) return; // o mesmo clique que tirou o foco
        if (apps == null || (DateTime.Now - appsLidos).TotalMinutes > 10) LeApps();
        LeRecentesFundo();
        Rele();
        todos = energia = menuAberto = false; sel = 0;
        raiz = Monta();
        Window w = new Window
        {
            Width = Largura, Height = 600, Topmost = true, Content = raiz, Title = "Iniciar",
            Left = (SystemParameters.PrimaryScreenWidth - Largura) / 2, Top = 0
        };
        Central.Vidro(w, raiz, 18, Color.FromArgb(105, 246, 248, 252));
        w.PreviewKeyDown += Teclado;
        w.Deactivated += delegate { if (!menuAberto) Fecha(); }; // o menu de contexto tira o foco sem fechar
        w.Closed += delegate { janela = null; fechada = DateTime.Now; Esquece(); };
        janela = w;
        Desenha(); // ajusta a altura antes de mostrar
        w.Show(); w.Activate(); Win.Traz(new WindowInteropHelper(w).Handle);
        Entra();
        busca.Focus();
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
        string termo = busca.Text.Trim();
        if (e.Key == Key.Escape)
        {
            if (energia) { energia = false; Desenha(); }   // primeiro o balao
            else if (busca.Text != "") busca.Text = "";
            else Fecha();
            e.Handled = true; return;
        }
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (termo != "") Ativa(termo);
            else { Button b = Keyboard.FocusedElement as Button; if (b != null) b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
            return;
        }
        if (termo != "" && (e.Key == Key.Up || e.Key == Key.Down))
        {
            int n = Filtra(apps ?? new List<App>(), termo).Count + 1; // o ultimo item e "Procurar arquivos"
            sel = (sel + (e.Key == Key.Down ? 1 : n - 1)) % n;
            e.Handled = true; Desenha();
        }
    }

    static void Ativa(string termo)
    {
        List<App> r = Filtra(apps ?? new List<App>(), termo);
        if (sel < r.Count) Abre(r[sel].Id);
        else Procura(termo);
    }

    // Abre sem registrar o alvo no log (pode ser arquivo recente ou o termo digitado).
    static void Executa(string alvo, string args)
    {
        try { Process.Start(new ProcessStartInfo(alvo, args) { UseShellExecute = true }); }
        catch (Exception) { Mac.Log("iniciar: nao abriu"); }
    }

    // .lnk ou arquivo que existe: abre o caminho direto. Qualquer outro id (inclusive caminho de app clasico): shell:AppsFolder.
    static void Abre(string alvo)
    {
        Fecha();
        if (Arq(alvo)) Executa(alvo, "");
        else Mac.Abre("explorer.exe", "\"" + Shell(alvo) + "\""); // aspas: ha ids com espaco e virgula
    }

    static void Procura(string termo)
    {
        Fecha();
        Executa("search-ms:query=" + Uri.EscapeDataString(termo), "");
    }

    // Reiniciar e desligar: o primeiro clique arma (o texto muda na mesma linha), o segundo em ate 3 s confirma.
    static void Energia(ref DateTime? pend, string args)
    {
        DateTime? antes = pend;
        if (Central.Confirma(ref pend)) { Fecha(); Executa("shutdown.exe", args); return; }
        if (pend == antes) return; // duplo clique
        Desenha();
        DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        t.Tick += delegate { t.Stop(); Desenha(); };
        t.Start();
    }

    [DllImport("user32.dll")] static extern bool LockWorkStation();
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

    // ---- conteudo ----
    static void Desenha()
    {
        if (corpo == null || (janela == null && !sincrono)) return;
        string termo = busca.Text.Trim();
        int n = termo == "" ? 0 : Filtra(apps ?? new List<App>(), termo).Count + 1;
        sel = Math.Min(sel, Math.Max(0, n - 1));
        corpo.Content = Conteudo(termo);
        rodape.Content = Rodape();
        balao.Child = Balao();
        balao.Visibility = camada.Visibility = energia ? Visibility.Visible : Visibility.Collapsed;
        if (termo == "") Dimensiona();
    }

    static Border Monta()
    {
        busca = new TextBox
        {
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Central.Tinta, CaretBrush = Central.Tinta,
            FontSize = 14, Margin = new Thickness(36, 0, 0, 0), Padding = new Thickness(0, 0, 12, 0), VerticalContentAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(busca, T("Pesquisar", "Search"));
        dica = Central.Txt(T("Pesquisar", "Search"), 14, FontWeights.Normal, 0.45);
        dica.Margin = new Thickness(36, 0, 12, 0); dica.VerticalAlignment = VerticalAlignment.Center; dica.IsHitTestVisible = false;
        busca.TextChanged += delegate { sel = 0; dica.Visibility = busca.Text == "" ? Visibility.Visible : Visibility.Collapsed; Desenha(); };
        busca.GotKeyboardFocus += delegate { caixa.BorderBrush = Central.Pincel(Color.FromArgb(150, 10, 132, 255)); };
        busca.LostKeyboardFocus += delegate { caixa.BorderBrush = Brushes.Transparent; };
        FrameworkElement lupa = Central.Icone("procurar", 16, Central.Tinta);
        lupa.Margin = new Thickness(14, 0, 0, 0); lupa.HorizontalAlignment = HorizontalAlignment.Left; lupa.VerticalAlignment = VerticalAlignment.Center; lupa.Opacity = 0.6;
        Grid campo = new Grid();
        campo.Children.Add(lupa); campo.Children.Add(busca); campo.Children.Add(dica);
        caixa = new Border { Height = 40, CornerRadius = new CornerRadius(12), Background = Central.Branco(0.35), BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent, Child = campo };

        corpo = new ContentControl();
        rodape = new ContentControl();
        Border topo = new Border { Padding = new Thickness(24, 24, 24, 12), Child = caixa };
        DockPanel.SetDock(topo, System.Windows.Controls.Dock.Top);
        DockPanel.SetDock(rodape, System.Windows.Controls.Dock.Bottom);
        desloca = new TranslateTransform();
        rolagem = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Content = corpo, RenderTransform = desloca, Resources = BarraFina };
        DockPanel p = new DockPanel();
        p.Children.Add(topo); p.Children.Add(rodape); p.Children.Add(rolagem);

        // energia: balao pequeno por cima, encostado a direita e logo acima do botao; clique fora fecha
        camada = new Border { Background = Brushes.Transparent, Visibility = Visibility.Collapsed };
        camada.MouseLeftButtonDown += delegate { energia = false; Desenha(); };
        balao = new Border
        {
            Width = 220, CornerRadius = new CornerRadius(12), Padding = new Thickness(6),
            Background = Central.Pincel(Color.FromRgb(248, 249, 252)), BorderBrush = Central.Preto(0.12), BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 24, 70),
            Visibility = Visibility.Collapsed
        };
        Grid g = new Grid();
        g.Children.Add(p); g.Children.Add(camada); g.Children.Add(balao);

        Border r = Central.Moldura();
        r.Width = Largura;
        r.Child = new Border { BorderBrush = Central.Preto(0.12), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18), Child = g };
        return r;
    }

    static FrameworkElement Conteudo(string termo)
    {
        StackPanel s = new StackPanel();
        if (apps == null) s.Children.Add(Central.Txt(T("Carregando aplicativos\u2026", "Loading apps\u2026"), 12, FontWeights.Normal, 0.6));
        if (termo != "") Resultados(s, termo);
        else if (todos) Lista(s);
        else Inicio(s);
        return new Border { Padding = new Thickness(24, 0, 24, 8), Child = s };
    }

    static TextBlock Titulo(string t)
    {
        TextBlock x = Central.Txt(t, 13, FontWeights.SemiBold, 0.7);
        x.Margin = new Thickness(0, 8, 0, 8); x.VerticalAlignment = VerticalAlignment.Center;
        return x;
    }

    // Botao discreto de 28 px, alinhado ao titulo; fundo claro so ao passar o mouse.
    static FrameworkElement Cabeca(string titulo, string rotulo, Action clique)
    {
        Button b = Central.Botao(Central.Txt(rotulo, 12, FontWeights.Normal), 8, Brushes.Transparent, clique, rotulo);
        b.Height = 28; b.Padding = new Thickness(10, 0, 10, 0); b.VerticalAlignment = VerticalAlignment.Center;
        b.MouseEnter += delegate { b.Background = Central.Branco(0.5); };
        b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
        return Central.Linha(null, Titulo(titulo), b);
    }

    static void Inicio(StackPanel s)
    {
        s.Children.Add(Cabeca(T("Fixados", "Pinned"), T("Todos os apps", "All apps") + " \u203A", delegate { Troca(true); }));
        UniformGrid g = new UniformGrid { Columns = 6, Margin = new Thickness(0, 4, 0, 12) };
        for (int i = 0; i < fixos.Count; i++) g.Children.Add(Ladrilho(fixos[i]));
        s.Children.Add(g);
        if (!recentesOff && recentes.Count > 0)
        {
            UniformGrid r = new UniformGrid { Columns = 2 };
            foreach (Recente x in recentes)
            {
                string alvo = x.Alvo;
                r.Children.Add(Linha(Figura(alvo, 32, x.Nome, false), x.Nome, false, delegate { Abre(alvo); }, x.Nome));
            }
            s.Children.Add(Cartao(new Thickness(10), Pilha(r, T("Recentes", "Recent"))));
        }
    }

    // Titulo de secao em cima do conteudo.
    static FrameworkElement Pilha(FrameworkElement conteudo, string titulo)
    {
        StackPanel p = new StackPanel();
        p.Children.Add(Titulo(titulo));
        p.Children.Add(conteudo);
        return p;
    }

    // Cartao translucido como os da Central (raio 14, borda branca fina).
    static Border Cartao(Thickness p, UIElement filho)
    {
        return new Border { Background = Central.Branco(0.35), CornerRadius = new CornerRadius(14), BorderBrush = Brushes.White, BorderThickness = new Thickness(0.5), Padding = p, Child = filho };
    }

    static void Lista(StackPanel s)
    {
        s.Children.Add(Cabeca(T("Todos os apps", "All apps"), "\u2039 " + T("Voltar", "Back"), delegate { Troca(false); }));
        if (apps != null) foreach (App a in apps) s.Children.Add(AppLinha(a.Nome, a.Id, false));
    }

    static void Resultados(StackPanel s, string termo)
    {
        List<App> r = Filtra(apps ?? new List<App>(), termo);
        StackPanel lista = new StackPanel();
        for (int i = 0; i < r.Count; i++) lista.Children.Add(AppLinha(r[i].Nome, r[i].Id, i == sel));
        lista.Children.Add(Linha(Central.Icone("procurar", 20, Central.Tinta), T("Procurar arquivos no Explorador", "Search files in File Explorer"), sel == r.Count,
            delegate { Procura(termo); }, T("Procurar arquivos no Explorador", "Search files in File Explorer")));
        s.Children.Add(Cartao(new Thickness(6), lista));
    }

    // Ladrilho de fixado: icone e nome no centro da coluna.
    static Button Ladrilho(Fixo f)
    {
        TextBlock nome = Central.Txt(f.Nome, 12, FontWeights.Normal);
        nome.TextWrapping = TextWrapping.Wrap; nome.TextTrimming = TextTrimming.CharacterEllipsis; nome.MaxHeight = 36; nome.TextAlignment = TextAlignment.Center;
        string alvo = f.Alvo;
        FrameworkElement fig = Figura(alvo, 48, f.Nome);
        fig.HorizontalAlignment = HorizontalAlignment.Center;
        StackPanel corpoLadrilho = Central.Pilha(6, fig, nome);
        Button b = Central.Botao(corpoLadrilho, 12, Brushes.Transparent, delegate { Abre(alvo); }, f.Nome);
        b.Padding = new Thickness(4, 6, 4, 4); b.VerticalContentAlignment = VerticalAlignment.Top; b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Realce(b, fig, false);
        b.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { Menu(b, f.Nome, alvo); e.Handled = true; };
        return b;
    }

    static Button AppLinha(string nome, string alvo, bool selecionada)
    {
        Button b = Linha(Figura(alvo, 28, nome), nome, selecionada, delegate { Abre(alvo); }, nome);
        b.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { Menu(b, nome, alvo); e.Handled = true; };
        return b;
    }

    // Linha de lista: icone e nome centralizados na vertical. Selecionada: fundo azul e texto branco.
    static Button Linha(FrameworkElement ico, string texto, bool selecionada, Action clique, string nome)
    {
        ico.Margin = new Thickness(0, 0, 10, 0); ico.VerticalAlignment = VerticalAlignment.Center;
        TextBlock t = Central.Txt(texto, 13, FontWeights.Normal);
        t.VerticalAlignment = VerticalAlignment.Center;
        if (selecionada) t.Foreground = Brushes.White;
        Button b = Central.Botao(Central.Linha(ico, t), 10, selecionada ? Central.Azul : Brushes.Transparent, clique, nome);
        b.Padding = new Thickness(8, 6, 8, 6); b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Realce(b, ico, selecionada);
        return b;
    }

    // Passar o mouse: fundo branco translucido e icone a 1,06. Foco do teclado: contorno azul.
    static void Realce(Button b, FrameworkElement ico, bool escolhida)
    {
        ScaleTransform st = new ScaleTransform(1, 1);
        ico.RenderTransformOrigin = new Point(0.5, 0.5); ico.RenderTransform = st;
        b.MouseEnter += delegate { if (!escolhida) b.Background = Central.Branco(0.5); Escala(st, 1.06); };
        b.MouseLeave += delegate { if (!escolhida) b.Background = Brushes.Transparent; Escala(st, 1); };
        b.GotKeyboardFocus += delegate { b.BorderBrush = Central.Azul; b.BorderThickness = new Thickness(1.5); };
        b.LostKeyboardFocus += delegate { b.BorderThickness = new Thickness(0); };
    }

    // Fixar ou desafixar. Abrir o menu tira o foco da janela: Deactivated nao fecha enquanto menuAberto.
    static void Menu(UIElement quem, string nome, string alvo)
    {
        bool fixo = Fixado(alvo);
        MenuItem it = new MenuItem { Header = fixo ? T("Desafixar", "Unpin") : T("Fixar", "Pin") };
        it.Click += delegate { if (fixo) Desafixa(alvo); else Fixa(nome, alvo); Desenha(); };
        ContextMenu m = Dock.Claro(new ContextMenu { PlacementTarget = quem });
        m.Items.Add(it);
        m.Closed += delegate
        {
            menuAberto = false;
            if (janela == null) return;
            uint pid; GetWindowThreadProcessId(Win.GetForegroundWindow(), out pid);
            if (pid == (uint)Process.GetCurrentProcess().Id) janela.Activate(); else Fecha(); // foi para outro programa
        };
        menuAberto = true;
        m.IsOpen = true;
    }

    // Rodape: conta, botao de energia. Linha fina em cima.
    static FrameworkElement Rodape()
    {
        Grid f = new Grid { Margin = new Thickness(24, 8, 24, 14) };
        f.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        f.ColumnDefinitions.Add(new ColumnDefinition());
        f.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Brush fundoAv = foto != null ? (Brush)new ImageBrush(foto) : Central.Preto(0.1);
        Border av = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(16), Background = fundoAv };
        if (foto == null)
        {
            TextBlock ini = Central.Txt(string.IsNullOrEmpty(nomeConta) ? "?" : nomeConta.Substring(0, 1).ToUpperInvariant(), 13, FontWeights.SemiBold, 0.7);
            ini.HorizontalAlignment = HorizontalAlignment.Center; ini.VerticalAlignment = VerticalAlignment.Center;
            av.Child = ini;
        }
        TextBlock nm = Central.Txt(nomeConta, 13, FontWeights.SemiBold);
        nm.VerticalAlignment = VerticalAlignment.Center; nm.Margin = new Thickness(10, 0, 8, 0);
        Button pw = Central.Redondo("energia", T("Energia", "Power"), delegate { energia = !energia; Desenha(); });
        Grid.SetColumn(av, 0); Grid.SetColumn(nm, 1); Grid.SetColumn(pw, 2);
        f.Children.Add(av); f.Children.Add(nm); f.Children.Add(pw);
        return new Border { BorderBrush = Central.Preto(0.08), BorderThickness = new Thickness(0, 1, 0, 0), Child = f };
    }

    // Balao da energia: linhas sem fundo proprio, so realce ao passar o mouse.
    static StackPanel Balao()
    {
        StackPanel s = new StackPanel();
        s.Children.Add(Item(T("Bloquear", "Lock"), delegate { Fecha(); LockWorkStation(); }));
        s.Children.Add(Item(T("Suspender", "Sleep"), delegate { Fecha(); WinForms.Application.SetSuspendState(WinForms.PowerState.Suspend, false, false); }));
        s.Children.Add(Item(Central.Confirmado(reiniciarPend, DateTime.Now) ? T("Clique de novo para reiniciar", "Click again to restart") : T("Reiniciar", "Restart"),
            delegate { Energia(ref reiniciarPend, "/r /t 0"); }));
        s.Children.Add(Item(Central.Confirmado(desligarPend, DateTime.Now) ? T("Clique de novo para desligar", "Click again to shut down") : T("Desligar", "Shut down"),
            delegate { Energia(ref desligarPend, "/s /t 0"); }));
        return s;
    }

    static Button Item(string texto, Action clique)
    {
        Button b = Central.Botao(Central.Txt(texto, 13, FontWeights.Normal), 8, Brushes.Transparent, clique, texto);
        b.Padding = new Thickness(10, 7, 10, 7); b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        b.MouseEnter += delegate { b.Background = Central.Branco(0.6); };
        b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
        return b;
    }

    // ---- gancho da tecla Windows sozinha (mesma logica de TeclaWin do Bolinhas) ----
    struct Est { public bool Desce, Outra; public uint T; }

    // true = injetar a tecla neutra agora (o Iniciar do Windows nao abre)
    static bool Passo(ref Est e, bool win, bool desce, uint t)
    {
        if (!win) { if (desce) e.Outra = true; return false; }
        if (desce)
        {
            // repeticao automatica nunca volta depois de outra tecla; entao isto e um novo aperto
            if (!e.Desce || e.Outra || t - e.T > 1500) e.Outra = false;
            e.Desce = true; e.T = t;
            return false;
        }
        bool so = e.Desce && !e.Outra;
        e.Desce = false; e.Outra = false;
        return so;
    }

    delegate IntPtr HookProc(int n, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr Janela; public uint Mensagem; public IntPtr W, L; public uint Tempo; public int X, Y; }
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, HookProc f, IntPtr mod, uint th);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string n);
    [DllImport("user32.dll")] static extern uint SendInput(uint n, IntPtr entradas, int cb);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint min, uint max);
    [DllImport("user32.dll")] static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, IntPtr f);

    static readonly IntPtr Marca = (IntPtr)0x496E69; // marca das teclas injetadas por nos
    static Est est;
    static IntPtr gancho, entrada;
    static HookProc proc;

    static void Gancho()
    {
        Thread t = new Thread(GanchoCorpo, 256 * 1024);
        t.IsBackground = true; t.Start();
    }

    // INPUT x64 = 40 bytes; KEYBDINPUT em 8: vk, scan, flags (2 = keyup), extra (em 24).
    static void GanchoCorpo()
    {
        entrada = Marshal.AllocHGlobal(2 * 40);
        for (int i = 0; i < 2 * 40; i++) Marshal.WriteByte(entrada, i, 0);
        for (int k = 0; k < 2; k++)
        {
            Marshal.WriteInt32(entrada, k * 40, 1);
            Marshal.WriteInt16(entrada, k * 40 + 8, 0xE8);
            Marshal.WriteInt32(entrada, k * 40 + 12, k * 2);
            Marshal.WriteIntPtr(entrada, k * 40 + 24, Marca);
        }
        proc = Filtro;
        gancho = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0);
        if (gancho == IntPtr.Zero) { Mac.Log("gancho de teclado nao instalado"); return; }
        SetTimer(IntPtr.Zero, IntPtr.Zero, 60000, IntPtr.Zero); // o Windows descarta em silencio ganchos lentos: renova
        MSG m;
        while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0)
            if (!saindo && m.Mensagem == 0x0113 && (!est.Desce || (GetAsyncKeyState(0x5B) >= 0 && GetAsyncKeyState(0x5C) >= 0))) // Win+L perde o soltar
            {
                UnhookWindowsHookEx(gancho);
                gancho = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0);
            }
    }

    static volatile bool saindo;
    public static void SoltaGancho() { saindo = true; if (gancho != IntPtr.Zero) UnhookWindowsHookEx(gancho); }

    // Nao guarda nem registra teclas. Nunca engole nada.
    static IntPtr Filtro(int n, IntPtr w, IntPtr l)
    {
        if (n == 0)
        {
            int f = Marshal.ReadInt32(l, 8);
            int vk = Marshal.ReadInt32(l);
            if ((f & 0x10) != 0) // injetada: so conta como "outra tecla" (macros). 0xE8 e a neutra, nossa ou do Bolinhas.
            {
                if (vk != 0xE8 && vk != 0x5B && vk != 0x5C) est.Outra = true;
            }
            else
            {
                if (Passo(ref est, vk == 0x5B || vk == 0x5C, (f & 0x80) == 0, (uint)Marshal.ReadInt32(l, 12)))
                {
                    SendInput(2, entrada, 40);
                    disp.BeginInvoke((Action)Alterna);
                }
            }
        }
        return CallNextHookEx(gancho, n, w, l);
    }

    // ---- partida, testes e prova ----

    // Partida normal (nunca em --teste ou --prova): le a conta, agenda os aplicativos e liga a tecla Windows.
    public static void Prepara()
    {
        disp = Application.Current.Dispatcher;
        LeConta();
        Rele();
        if (TeclaLigada(linhas)) Gancho();
        DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        t.Tick += delegate { t.Stop(); LeApps(); LeRecentesFundo(); };
        t.Start();
    }

    static string Nomes(List<App> l)
    {
        List<string> n = new List<string>();
        foreach (App a in l) n.Add(a.Nome);
        return string.Join("|", n.ToArray());
    }

    // Tipo de id de aplicativo, so para contagem: AUMID, .lnk, caminho ou outro.
    static string TipoId(string id)
    {
        if (id.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return "lnk";
        if (id.IndexOf('\\') >= 0) return "caminho";
        if (id.IndexOf('!') >= 0) return "aumid";
        return "outro";
    }

    public static void Teste()
    {
        List<App> l = new List<App>();
        foreach (string n in new[] { "Calculadora", "Calend\u00E1rio", "Caf\u00E9 Exemplo", "Bloco de Notas", "Notas R\u00E1pidas", "Configura\u00E7\u00F5es", "Para\u00EDso Mapas" })
            l.Add(new App { Nome = n, Id = n });
        Mac.Confere(Nomes(Filtra(l, "cal")) == "Calculadora|Calend\u00E1rio", "busca: comeca com o termo, sem acento");
        Mac.Confere(Nomes(Filtra(l, "CAFE")) == "Caf\u00E9 Exemplo", "busca: maiuscula e acento");
        Mac.Confere(Nomes(Filtra(l, "notas")) == "Notas R\u00E1pidas|Bloco de Notas", "busca: comeca antes de palavra");
        Mac.Confere(Nomes(Filtra(l, "ara")) == "Para\u00EDso Mapas", "busca: contem");
        Mac.Confere(Filtra(l, "  ").Count == 0, "busca: termo vazio nao lista");
        List<App> muitos = new List<App>();
        for (int i = 0; i < 10; i++) muitos.Add(new App { Nome = "App " + i, Id = "x" + i });
        Mac.Confere(Filtra(muitos, "app").Count == 8, "busca: no maximo 8");

        string[] ini = { "# comentario", "tecla=nao", "Nota=C:\\x\\a=b.lnk", "Calc=Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", "", "semigual" };
        List<Fixo> fx = Le(ini);
        Mac.Confere(fx.Count == 2 && fx[0].Nome == "Nota" && fx[0].Alvo == "C:\\x\\a=b.lnk" && fx[1].Nome == "Calc", "iniciar.txt: primeiro '=', comentario e linha ruim");
        Mac.Confere(!TeclaLigada(ini) && !TeclaLigada(new[] { "tecla = nao" }) && TeclaLigada(new[] { "# so comentario" }), "tecla=nao desliga o gancho");
        List<string> novo = Muda(new List<string>(ini), "Teste", "Outro.Id!App");
        List<string> tirado = Tira(novo, "C:\\x\\a=b.lnk");
        Mac.Confere(string.Join("\n", tirado.ToArray()) == "# comentario\ntecla=nao\nCalc=Microsoft.WindowsCalculator_8wekyb3d8bbwe!App\n\nsemigual\nTeste=Outro.Id!App",
            "regravacao: comentarios, tecla=nao e linhas ruins ficam");

        Mac.Confere(Le(Muda(new List<string>(), "#A=b", "x"))[0].Nome == "A-b", "iniciar.txt: nome com = ou #");
        Mac.Confere(TemAlvo(Le(new[] { "Calc=Fake.Calc!App" }), "fake.calc!app") && !TemAlvo(Le(new[] { "Calc=Fake.Calc!App" }), "outro"), "importa: alvo ja fixado nao repete, sem diferenciar maiusculas");
        Mac.Confere(PrecisaImportar(new List<string> { "tecla=nao" }) && !PrecisaImportar(new List<string> { Titulo1 }) && PrecisaImportar(new List<string> { "a=b" }), "quando importa os fixados");
        List<App> ap = new List<App> { new App { Nome = "Exemplo App", Id = "Fake.Exemplo_123!App" } };
        List<Fixo> lay = LeLayout("{\"pinnedList\":[{\"desktopAppLink\":\"%APPDATA%\\\\Microsoft\\\\Windows\\\\Start Menu\\\\Programs\\\\Foo Bar.lnk\"},{\"packagedAppId\":\"Fake.Exemplo_123!App\"},{\"packagedAppId\":\"Sumiu.App!App\"}]}", ap);
        Mac.Confere(lay.Count == 2 && lay[0].Nome == "Foo Bar" && lay[0].Alvo.IndexOf('%') < 0 && lay[1].Nome == "Exemplo App", "layout do Windows: .lnk com variavel, app que sumiu fora");
        Mac.Confere(LeLayout("{\"pinnedList\":[{\"desktopAppId\":\"Fake.Exemplo_123!App\"}]}", ap).Count == 1, "layout do Windows: desktopAppId vale como packagedAppId");

        Est e = new Est();
        bool a1 = Passo(ref e, true, true, 1000), a2 = Passo(ref e, true, false, 1100);          // Win sozinha
        bool b1 = Passo(ref e, true, true, 2000), b2 = Passo(ref e, false, true, 2050), b3 = Passo(ref e, true, false, 2100); // Win + outra
        bool c1 = Passo(ref e, true, true, 3000), c2 = Passo(ref e, true, true, 3100), c3 = Passo(ref e, true, false, 3200);  // repeticao da Win
        Mac.Confere(!a1 && a2 && !b1 && !b2 && !b3 && !c1 && !c2 && c3, "tecla Windows: so abre sozinha, repeticao nao conta");

        // Contagens e tempos apenas (nenhum nome ou caminho sai daqui).
        List<App> todosApps = null;
        Stopwatch sw = Stopwatch.StartNew();
        Thread th = new Thread(delegate() { todosApps = Enumera(); });
        th.SetApartmentState(ApartmentState.STA); th.Start(); th.Join();
        sw.Stop();
        Mac.Confere(todosApps != null && todosApps.Count > 0, "enumeracao de aplicativos");
        if (todosApps == null) return;
        int aumid = 0, lnk = 0, caminho = 0, outro = 0;
        foreach (App a in todosApps)
        {
            string tp = TipoId(a.Id);
            if (tp == "aumid") aumid++; else if (tp == "lnk") lnk++; else if (tp == "caminho") caminho++; else outro++;
        }
        Console.WriteLine("enumeracao: " + todosApps.Count + " itens em " + sw.ElapsedMilliseconds + " ms; ids: aumid=" + aumid + " lnk=" + lnk + " caminho=" + caminho + " outro=" + outro);

        // Export-StartLayout de verdade (arquivo temporario): quantos fixados e quantos com icone.
        Stopwatch sw2 = Stopwatch.StartNew();
        string json = null;
        Thread th2 = new Thread(delegate() { json = ExportaJson(); });
        th2.SetApartmentState(ApartmentState.STA); th2.Start(); th2.Join();
        sw2.Stop();
        if (json == null) { Console.WriteLine("export: o Windows nao devolveu o layout"); return; }
        // contagem crua das entradas do layout (sem nomes)
        int entradas = 0, lnkRaw = 0, appsRaw = 0;
        IDictionary<string, object> raizJson = new JavaScriptSerializer().DeserializeObject(json) as IDictionary<string, object>;
        object pl;
        if (raizJson != null && raizJson.TryGetValue("pinnedList", out pl) && pl is System.Collections.IEnumerable)
            foreach (object o in (System.Collections.IEnumerable)pl)
            {
                entradas++;
                IDictionary<string, object> it = o as IDictionary<string, object>;
                if (it != null && it.ContainsKey("desktopAppLink")) lnkRaw++;
                else if (it != null && it.ContainsKey("packagedAppId")) appsRaw++;
            }
        Console.WriteLine("export: entradas=" + entradas + " (.lnk=" + lnkRaw + ", apps=" + appsRaw + ")");
        List<Fixo> reais = LeLayout(json, todosApps);
        int comIcone = 0;
        foreach (Fixo f in reais)
        {
            ImageSource s = Win.Icone(Shell(f.Alvo), 48, false);
            if (s == null) { try { s = Dock.Trocado(Chaves(f.Alvo)); } catch (Exception) { } }
            if (s != null) comIcone++;
        }
        Console.WriteLine("export: " + reais.Count + " fixados lidos em " + sw2.ElapsedMilliseconds + " ms, com icone: " + comIcone);
    }

    public static void Prova(string pasta)
    {
        sincrono = true; disp = Application.Current.Dispatcher;
        nomeConta = "Pessoa Exemplo"; foto = null; recentesOff = false;
        apps = new List<App>
        {
            new App { Nome = "Calculadora", Id = "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App" },
            new App { Nome = "Configura\u00E7\u00F5es", Id = "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel" },
            new App { Nome = "Editor Exemplo", Id = "Fake.Editor_000!App" },
            new App { Nome = "Exemplo M\u00FAsica", Id = "Fake.Musica_000!App" },
            new App { Nome = "Explorador de Arquivos", Id = @"C:\Windows\explorer.exe" },
            new App { Nome = "Bloco de Notas", Id = @"C:\Windows\System32\notepad.exe" },
            new App { Nome = "Calend\u00E1rio Exemplo", Id = "Fake.Calendario_000!App" },
            new App { Nome = "Mapas Exemplo", Id = "Fake.Mapas_000!App" }
        };
        // 21 fixados (como na conta de teste): icones reais onde ha embutido; o resto ganha o quadrado com a inicial
        string[] nomes = { "Explorador", "Configura\u00E7\u00F5es", "Calculadora", "Bloco de Notas", "Exemplo M\u00FAsica", "Editor Exemplo",
            "Calend\u00E1rio Exemplo", "Mapas Exemplo", "Fotos Exemplo", "Rel\u00F3gio Exemplo", "C\u00E2mera Exemplo", "Capturas Exemplo",
            "Terminal Exemplo", "Paint Exemplo", "Loja Exemplo", "Notas Exemplo", "Navegador Exemplo", "Email Exemplo", "M\u00EDdia Exemplo",
            "Gravador Exemplo", "Tarefas Exemplo" };
        string[] alvos = { @"C:\Windows\explorer.exe", apps[1].Id, apps[0].Id, @"C:\Windows\System32\notepad.exe", "Fake.Musica_000!App", "Fake.Editor_000!App",
            "Fake.Calendario_000!App", "Fake.Mapas_000!App", "Fake.Fotos_000!App", "Microsoft.WindowsAlarms_8wekyb3d8bbwe!App", "Microsoft.WindowsCamera_8wekyb3d8bbwe!App",
            "Fake.Captura_000!App", "Microsoft.WindowsTerminal_8wekyb3d8bbwe!App", "Microsoft.Paint_8wekyb3d8bbwe!App", "Microsoft.WindowsStore_8wekyb3d8bbwe!App",
            "Fake.Notas_000!App", "Fake.Navegador_000!App", "Fake.Email_000!App", "Fake.Midia_000!App", "Fake.Gravador_000!App", "Fake.Tarefas_000!App" };
        fixos = new List<Fixo>();
        for (int i = 0; i < nomes.Length; i++) fixos.Add(new Fixo { Nome = nomes[i], Alvo = alvos[i] });
        recentes = new List<Recente>
        {
            new Recente { Nome = "Relat\u00F3rio exemplo" }, new Recente { Nome = "Planilha exemplo" },
            new Recente { Nome = "Apresenta\u00E7\u00E3o exemplo" }, new Recente { Nome = "M\u00FAsica exemplo" }
        };
        Quadro(pasta, "iniciar.png", "", false, false);
        Quadro(pasta, "iniciar-todos.png", "", false, true);
        Quadro(pasta, "iniciar-busca.png", "ex", false, false);
        Quadro(pasta, "iniciar-energia.png", "", true, false);
    }

    static void Quadro(string pasta, string arquivo, string termo, bool menu, bool lista)
    {
        Border b = Monta();
        raiz = b;
        b.Background = Central.Pincel(Color.FromArgb(215, 246, 248, 252));
        energia = menu; todos = lista;
        Desenha(); // a altura vem da lista sem busca; a busca depois nao a muda
        if (termo != "") busca.Text = termo;
        Desenha();
        Console.WriteLine(arquivo + ": altura " + b.Height);
        Central.SobreFundo(b, Path.Combine(pasta, arquivo));
    }
}
