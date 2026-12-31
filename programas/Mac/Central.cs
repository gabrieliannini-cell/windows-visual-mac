using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Forma = System.Windows.Shapes;
using WinForms = System.Windows.Forms;
using Radios = Windows.Devices.Radios;
using Bt = Windows.Devices.Bluetooth;
using Enumeracao = Windows.Devices.Enumeration;
using Controle = Windows.Media.Control;

// Central de ajustes, aberta pela barra. Toda leitura e escrita do sistema roda numa unica thread de trabalho.
static class Central
{
    const double Largura = 330;
    const int JanelaConfirmacao = 3000; // ms para o segundo clique
    static readonly bool Pt = CultureInfo.CurrentUICulture.Name.StartsWith("pt", StringComparison.OrdinalIgnoreCase);
    static string T(string pt, string en) { return Pt ? pt : en; }

    // ---- estado ----
    sealed class Monitor { public string Id, Nome; public int Valor; }
    sealed class Saida { public string Id, Nome; public bool Padrao; }
    sealed class Faixa { public string Titulo, Autor; public bool Tocando, Anterior, Proxima; public ImageSource Capa; }
    sealed class Estado
    {
        public bool? Wifi, Bluetooth; // null = sem radio
        public bool Conectado, Escuro;
        public string Aparelho; // aparelho Bluetooth conectado
        public List<Monitor> Monitores = new List<Monitor>();
        public int Volume = -1; public bool Mudo;
        public List<Saida> Saidas = new List<Saida>();
        public Faixa Midia;
        public int Bateria = -1, Resta = -1; public bool NaTomada;

        public string Assinatura()
        {
            string s = Wifi + "|" + Bluetooth + Conectado + Escuro + Aparelho + "|" + Volume + Mudo + "|" + Bateria + "|" + Resta + NaTomada;
            foreach (Monitor m in Monitores) s += "|" + m.Id + m.Valor;
            foreach (Saida o in Saidas) s += "|" + o.Id + o.Padrao;
            if (Midia != null) s += "|" + Midia.Titulo + Midia.Autor + Midia.Tocando + (Midia.Capa != null);
            return s;
        }
    }

    // ---- funcoes puras ----
    static Color CorBateria(int pct) { return pct >= 70 ? Cor("#34c759") : pct >= 40 ? Cor("#ffcc00") : pct >= 20 ? Cor("#ff9500") : Cor("#ff3b30"); }

    static string FormataTempo(int s)
    {
        if (s <= 0) return "";
        if (s < 60) return T("menos de 1 min", "less than 1 min");
        int min = (s + 30) / 60, h = min / 60, m = min % 60;
        return h == 0 ? m + " min" : m == 0 ? h + " h" : h + " h " + m + " min";
    }

    // Desligar o Bluetooth com aparelho conectado, ou sem outro radio ligado, derruba mouse/fone: pede outro clique.
    static bool PrecisaConfirmar(bool ligado, bool aparelho, bool outros) { return ligado && (aparelho || !outros); }
    internal static bool Confirmado(DateTime? pendente, DateTime agora) { return pendente != null && (agora - pendente.Value).TotalMilliseconds <= JanelaConfirmacao; }

    // ---- thread de trabalho: o ultimo pedido de cada chave substitui o anterior (arrasto de slider) ----
    static readonly List<KeyValuePair<string, Action>> pedidos = new List<KeyValuePair<string, Action>>(); // em ordem: a releitura vem depois da escrita
    static readonly AutoResetEvent sinal = new AutoResetEvent(false);
    static Thread trabalho;
    static volatile int escritas; // sobe a cada escrita pedida; leitura pedida antes dela e descartada

    static void Pede(string chave, Action a)
    {
        lock (pedidos)
        {
            if (chave != "ler" && chave != "ler tudo") escritas++;
            pedidos.RemoveAll(delegate(KeyValuePair<string, Action> p) { return p.Key == chave; });
            pedidos.Add(new KeyValuePair<string, Action>(chave, a));
        }
        if (trabalho == null)
        {
            trabalho = new Thread(delegate()
            {
                while (true)
                {
                    sinal.WaitOne();
                    while (true)
                    {
                        string k = null; Action f = null;
                        lock (pedidos)
                        {
                            if (pedidos.Count > 0) { k = pedidos[0].Key; f = pedidos[0].Value; pedidos.RemoveAt(0); }
                        }
                        if (f == null) break;
                        Tenta(k, f);
                    }
                }
            });
            trabalho.IsBackground = true; trabalho.Start();
        }
        sinal.Set();
    }

    static readonly HashSet<string> avisados = new HashSet<string>();
    static void Tenta(string nome, Action a)
    {
        try { a(); }
        catch (Exception e) { lock (avisados) if (avisados.Add(nome + e.Message)) Mac.Log("central, " + nome + ": " + e.Message); }
    }

    // Sem System.Runtime.WindowsRuntime (exigiria o Windows.winmd do SDK): espera na propria thread de trabalho.
    static R Espera<R>(Windows.Foundation.IAsyncOperation<R> op)
    {
        for (int i = 0; op.Status == Windows.Foundation.AsyncStatus.Started; i++)
        {
            if (i > 500) throw new TimeoutException("WinRT");
            Thread.Sleep(10);
        }
        return op.GetResults();
    }

    // ---- audio (Core Audio) ----
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumerador { [PreserveSig] int Listar(int fluxo, int estados, out IColecao c); [PreserveSig] int Padrao(int fluxo, int papel, out IDispositivo d); }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IColecao { [PreserveSig] int Conta(out int n); [PreserveSig] int Item(int i, out IDispositivo d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDispositivo
    {
        [PreserveSig] int Ativar(ref Guid iid, int ctx, IntPtr p, out IVolume v);
        [PreserveSig] int Propriedades(int acesso, out IPropriedades s);
        [PreserveSig] int Id([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct Chave { public Guid F; public uint Id; }
    [StructLayout(LayoutKind.Sequential)] struct Variante { public ushort Vt, A, B, C; public IntPtr P, P2; }
    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropriedades { void Conta(); void Em(); [PreserveSig] int Le(ref Chave k, out Variante v); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume
    {
        void P3(); void P4(); void P5(); void P6();
        [PreserveSig] int Define(float n, IntPtr ctx);
        void P8();
        [PreserveSig] int Le(out float n);
        void P10(); void P11(); void P12(); void P13();
        [PreserveSig] int DefineMudo([MarshalAs(UnmanagedType.Bool)] bool m, IntPtr ctx);
        [PreserveSig] int LeMudo([MarshalAs(UnmanagedType.Bool)] out bool m);
    }
    // ponytail: nao ha API documentada para trocar a saida padrao; IPolicyConfig e a que todo trocador usa
    // desde o Windows 7. Se falhar, abre os ajustes de som.
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class Politica { }
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolitica
    {
        void P3(); void P4(); void P5(); void P6(); void P7(); void P8(); void P9(); void P10(); void P11(); void P12();
        [PreserveSig] int Padrao([MarshalAs(UnmanagedType.LPWStr)] string id, int papel);
    }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variante v);

    static IVolume VolumePadrao()
    {
        IDispositivo d; IVolume v; Guid g = typeof(IVolume).GUID;
        if (((IEnumerador)new Barra.MMDeviceEnumerator()).Padrao(0, 1, out d) != 0 || d.Ativar(ref g, 23, IntPtr.Zero, out v) != 0) return null;
        return v;
    }

    static void LeSom(Estado e)
    {
        IVolume v = VolumePadrao();
        if (v == null) return;
        float n; bool m; v.Le(out n); v.LeMudo(out m);
        e.Volume = (int)Math.Round(n * 100); e.Mudo = m;
        IEnumerador en = (IEnumerador)new Barra.MMDeviceEnumerator();
        IDispositivo padrao; string idPadrao = null; IColecao c; int total;
        if (en.Padrao(0, 1, out padrao) == 0) padrao.Id(out idPadrao);
        if (en.Listar(0, 1 /*ativos*/, out c) != 0 || c.Conta(out total) != 0) return;
        for (int i = 0; i < total; i++)
        {
            IDispositivo d; IPropriedades p; string id;
            if (c.Item(i, out d) != 0 || d.Id(out id) != 0 || d.Propriedades(0, out p) != 0) continue;
            Chave k = new Chave { F = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Id = 14 }; Variante x = new Variante();
            string nome = p.Le(ref k, out x) == 0 && x.Vt == 31 ? Marshal.PtrToStringUni(x.P) : id;
            PropVariantClear(ref x);
            e.Saidas.Add(new Saida { Id = id, Nome = nome, Padrao = id == idPadrao });
        }
    }

    static void DefineSaida(string id)
    {
        try
        {
            IPolitica p = (IPolitica)new Politica();
            for (int papel = 0; papel < 3; papel++) Marshal.ThrowExceptionForHR(p.Padrao(id, papel));
        }
        catch (Exception e) { Mac.Log("saida de som: " + e.Message); Mac.Abre("ms-settings:sound"); }
    }

    // ---- brilho: WMI na tela do notebook, DDC/CI em monitor externo ----
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Fisico { public IntPtr H; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Nome; }
    delegate bool MonProc(IntPtr m, IntPtr dc, IntPtr r, IntPtr d);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr r, MonProc f, IntPtr d);
    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m, out uint n);
    [DllImport("dxva2.dll", CharSet = CharSet.Unicode)] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, uint n, [Out] Fisico[] f);
    [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr h, out uint min, out uint atual, out uint max);
    [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr h, uint v);
    [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint n, Fisico[] f);

    // Percorre os monitores fisicos; o indice e o que identifica cada um.
    static void Fisicos(Action<int, Fisico> a)
    {
        int i = 0;
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr m, IntPtr dc, IntPtr r, IntPtr d)
        {
            uint n;
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(m, out n) || n == 0) return true;
            Fisico[] f = new Fisico[n];
            if (!GetPhysicalMonitorsFromHMONITOR(m, n, f)) return true;
            foreach (Fisico x in f) a(i++, x);
            DestroyPhysicalMonitors(n, f);
            return true;
        }, IntPtr.Zero);
    }

    static List<Monitor> LeBrilho()
    {
        List<Monitor> l = new List<Monitor>();
        try // computador de mesa nao tem a classe: lanca "nao suportado", e nao e erro
        {
            using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\wmi", "SELECT InstanceName, CurrentBrightness FROM WmiMonitorBrightness WHERE Active=TRUE"))
                foreach (ManagementObject o in s.Get())
                    l.Add(new Monitor { Id = "wmi:" + o["InstanceName"], Nome = T("Tela integrada", "Built-in display"), Valor = Convert.ToInt32(o["CurrentBrightness"]) });
        }
        catch (ManagementException) { }
        Tenta("ddc", delegate
        {
            Fisicos(delegate(int i, Fisico f)
            {
                uint min, atual, max;
                if (GetMonitorBrightness(f.H, out min, out atual, out max) && max > min)
                    l.Add(new Monitor { Id = "ddc:" + i, Nome = f.Nome, Valor = (int)Math.Round(100.0 * (atual - min) / (max - min)) });
            });
        });
        return l;
    }

    static void DefineBrilho(string id, int v)
    {
        if (id.StartsWith("ddc:", StringComparison.Ordinal))
        {
            Fisicos(delegate(int i, Fisico f)
            {
                uint min, atual, max;
                if (id == "ddc:" + i && GetMonitorBrightness(f.H, out min, out atual, out max)) SetMonitorBrightness(f.H, (uint)(min + (max - min) * v / 100));
            });
            return;
        }
        using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=TRUE"))
            foreach (ManagementObject o in s.Get())
                if (id == "wmi:" + o["InstanceName"]) o.InvokeMethod("WmiSetBrightness", new object[] { 1u, (byte)v });
    }

    // ---- radios, tema, midia ----
    static void LeRadios(Estado e)
    {
        foreach (Radios.Radio r in Espera(Radios.Radio.GetRadiosAsync()))
        {
            if (r.Kind == Radios.RadioKind.WiFi) e.Wifi = r.State == Radios.RadioState.On;
            else if (r.Kind == Radios.RadioKind.Bluetooth) e.Bluetooth = r.State == Radios.RadioState.On;
        }
        foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
            if (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 && n.OperationalStatus == OperationalStatus.Up) e.Conectado = true;
        if (e.Bluetooth == true)
            foreach (string filtro in new[] { Bt.BluetoothDevice.GetDeviceSelectorFromConnectionStatus(Bt.BluetoothConnectionStatus.Connected), Bt.BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(Bt.BluetoothConnectionStatus.Connected) })
                foreach (Enumeracao.DeviceInformation d in Espera(Enumeracao.DeviceInformation.FindAllAsync(filtro)))
                    if (e.Aparelho == null) e.Aparelho = d.Name;
    }

    static void DefineRadio(Radios.RadioKind tipo, bool ligar)
    {
        Espera(Radios.Radio.RequestAccessAsync());
        foreach (Radios.Radio r in Espera(Radios.Radio.GetRadiosAsync()))
            if (r.Kind == tipo)
            {
                Radios.RadioAccessStatus s = Espera(r.SetStateAsync(ligar ? Radios.RadioState.On : Radios.RadioState.Off));
                if (s != Radios.RadioAccessStatus.Allowed) Mac.Abre(tipo == Radios.RadioKind.WiFi ? "ms-settings:network-wifi" : "ms-settings:bluetooth");
            }
    }

    const string Tema = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, string l, uint f, uint ms, out IntPtr r);

    static int LeTema(string nome)
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Tema)) return k == null ? 1 : (int)k.GetValue(nome, 1);
    }

    static void DefineEscuro(bool escuro)
    {
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Tema))
            foreach (string n in new[] { "AppsUseLightTheme", "SystemUsesLightTheme" }) k.SetValue(n, escuro ? 0 : 1, RegistryValueKind.DWord);
        IntPtr r;
        SendMessageTimeout((IntPtr)0xFFFF, 0x1A /*WM_SETTINGCHANGE*/, IntPtr.Zero, "ImmersiveColorSet", 2 /*aborta se travado*/, 200, out r);
    }

    static Controle.GlobalSystemMediaTransportControlsSession Sessao()
    {
        return Espera(Controle.GlobalSystemMediaTransportControlsSessionManager.RequestAsync()).GetCurrentSession();
    }

    static void LeMidia(Estado e)
    {
        Controle.GlobalSystemMediaTransportControlsSession s = Sessao();
        if (s == null) return;
        Controle.GlobalSystemMediaTransportControlsSessionMediaProperties p = Espera(s.TryGetMediaPropertiesAsync());
        Controle.GlobalSystemMediaTransportControlsSessionPlaybackInfo i = s.GetPlaybackInfo();
        Faixa f = new Faixa
        {
            Titulo = p.Title, Autor = p.Artist,
            Tocando = i.PlaybackStatus == Controle.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
            Anterior = i.Controls.IsPreviousEnabled, Proxima = i.Controls.IsNextEnabled
        };
        if (p.Thumbnail != null)
            Tenta("capa", delegate
            {
                Windows.Storage.Streams.IRandomAccessStreamWithContentType origem = Espera(p.Thumbnail.OpenReadAsync());
                Windows.Storage.Streams.DataReader leitor = new Windows.Storage.Streams.DataReader(origem);
                uint n = Espera<uint>(leitor.LoadAsync((uint)Math.Min(origem.Size, 8UL * 1024 * 1024)));
                byte[] dadosCapa = new byte[n]; leitor.ReadBytes(dadosCapa);
                using (MemoryStream st = new MemoryStream(dadosCapa))
                {
                    BitmapImage b = new BitmapImage();
                    b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 88; b.StreamSource = st; b.EndInit(); b.Freeze();
                    f.Capa = b;
                }
            });
        e.Midia = f;
    }

    static void LeBateria(Estado e)
    {
        WinForms.PowerStatus p = WinForms.SystemInformation.PowerStatus;
        if ((p.BatteryChargeStatus & WinForms.BatteryChargeStatus.NoSystemBattery) != 0 || p.BatteryLifePercent > 1) return;
        e.Bateria = (int)Math.Round(p.BatteryLifePercent * 100);
        e.Resta = p.BatteryLifeRemaining;
        e.NaTomada = p.PowerLineStatus == WinForms.PowerLineStatus.Online;
    }

    static List<Monitor> brilho = new List<Monitor>(); // ler por DDC/CI e lento: so ao abrir

    // Cada bloco falha sozinho: sem hardware ou com erro, ele simplesmente nao aparece.
    static Estado Le(bool comBrilho)
    {
        Estado e = new Estado();
        Tenta("som", delegate { LeSom(e); });
        if (comBrilho) Tenta("brilho", delegate { brilho = LeBrilho(); });
        e.Monitores = brilho;
        Tenta("radios", delegate { LeRadios(e); });
        Tenta("tema", delegate { e.Escuro = LeTema("AppsUseLightTheme") == 0; });
        Tenta("midia", delegate { LeMidia(e); });
        Tenta("bateria", delegate { LeBateria(e); });
        return e;
    }

    // ---- janela ----
    static Window janela;
    static Border raiz;
    static Estado estado = new Estado();
    static DispatcherTimer relogio;
    static DateTime fechada;
    static DateTime? btPendente, reiniciarPendente, desligarPendente;
    static bool energiaAberta, saidasAbertas;
    static string assinatura;

    public static void Alterna()
    {
        if (janela != null) { Fecha(); return; }
        if ((DateTime.Now - fechada).TotalMilliseconds < 300) return; // o mesmo clique que tirou o foco
        energiaAberta = saidasAbertas = false;
        btPendente = reiniciarPendente = desligarPendente = null;
        raiz = Moldura();
        Window w = new Window
        {
            Width = Largura, SizeToContent = SizeToContent.Height, Topmost = true, Content = raiz,
            Left = SystemParameters.PrimaryScreenWidth - Largura - 8, Top = 34, Title = "Central"
        };
        Vidro(w, raiz, 18, Color.FromArgb(105, 246, 248, 252));
        w.PreviewKeyDown += delegate(object s, KeyEventArgs k) { if (k.Key == Key.Escape) Fecha(); };
        w.Deactivated += delegate { Fecha(); };
        w.Closed += delegate { janela = null; fechada = DateTime.Now; relogio.Stop(); };
        janela = w;
        Desenha();
        relogio = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        relogio.Tick += delegate { Atualiza(false); };
        relogio.Start();
        w.Show(); w.Activate(); Win.Traz(new WindowInteropHelper(w).Handle);
        Atualiza(true);
    }

    static void Fecha()
    {
        Window w = janela;
        if (w == null) return;
        janela = null;
        Tenta("fechar", w.Close); // Deactivated chega de novo durante o Close
    }

    static void Atualiza(bool comBrilho)
    {
        Dispatcher d = Application.Current.Dispatcher;
        int vez = escritas; // pedida antes de uma escrita: a leitura chega velha e desfaria o clique
        Pede(comBrilho ? "ler tudo" : "ler", delegate
        {
            Estado e = Le(comBrilho);
            d.BeginInvoke((Action)delegate
            {
                if (janela == null || vez != escritas || Mouse.LeftButton == MouseButtonState.Pressed || e.Assinatura() == assinatura) return; // nao troca embaixo do arrasto
                estado = e; Desenha(true);
            });
        });
    }

    static void Desenha() { Desenha(false); }

    // 'refresco': releitura de 2 s. Mantem a rolagem e o foco do teclado (o slider nao pode perder o foco).
    static void Desenha(bool refresco)
    {
        assinatura = estado.Assinatura();
        ScrollViewer velho = raiz.Child as ScrollViewer;
        double rolagem = velho == null ? 0 : velho.VerticalOffset;
        FrameworkElement com = Keyboard.FocusedElement as FrameworkElement;
        string foco = refresco && com != null ? AutomationProperties.GetName(com) : "";
        // tela baixa: rola com a roda do mouse em vez de passar da borda
        ScrollViewer r = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false, MaxHeight = Math.Max(200, SystemParameters.PrimaryScreenHeight - 42), Content = Painel(estado) };
        raiz.Child = r;
        if (refresco && velho != null) { r.UpdateLayout(); r.ScrollToVerticalOffset(rolagem); }
        else if (energiaAberta) r.ScrollToEnd();
        if (foco != "") { raiz.UpdateLayout(); Foca(raiz, foco); }
    }

    // Devolve o foco ao controle de mesmo nome (o Deslizante usa o nome da chave).
    static bool Foca(DependencyObject d, string nome)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            DependencyObject c = VisualTreeHelper.GetChild(d, i);
            FrameworkElement f = c as FrameworkElement;
            if (f != null && f.Focusable && AutomationProperties.GetName(f) == nome && f.Focus()) return true;
            if (Foca(c, nome)) return true;
        }
        return false;
    }

    // Le uma vez ao iniciar: a primeira abertura ja sai com o tamanho certo.
    public static void Prepara()
    {
        Dispatcher d = Application.Current.Dispatcher;
        Pede("ler tudo", delegate { Estado e = Le(true); d.BeginInvoke((Action)delegate { if (janela == null) estado = e; }); });
    }


    // Manda para a thread de trabalho e rele em seguida.
    static void Faz(string chave, Action a) { Pede(chave, a); Atualiza(false); }

    // ---- vidro (acrilico), compartilhado com a Agenda ----
    [StructLayout(LayoutKind.Sequential)] struct Acento { public int Estado, Marcas; public uint Cor; public int Animacao; }
    [StructLayout(LayoutKind.Sequential)] struct Atributo { public int Id; public IntPtr Dados; public int Tamanho; }
    [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr h, ref Atributo a);
    [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr r, bool redesenha);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);

    // Janela sem moldura, cantos arredondados e desfoque atras. Sem desfoque: fundo opaco da mesma cor.
    // ponytail: o recorte por regiao tira a sombra externa do CSS e serrilha um pouco o canto.
    internal static void Vidro(Window w, Border b, double raio, Color tinta)
    {
        w.WindowStyle = WindowStyle.None; w.AllowsTransparency = true; w.Background = Brushes.Transparent; w.ResizeMode = ResizeMode.NoResize;
        w.ShowInTaskbar = false; w.WindowStartupLocation = WindowStartupLocation.Manual;
        b.Background = Pincel(Color.FromRgb(tinta.R, tinta.G, tinta.B));
        Action recorta = delegate
        {
            IntPtr h = new WindowInteropHelper(w).Handle;
            HwndSource f = HwndSource.FromHwnd(h);
            if (f == null) return;
            Matrix m = f.CompositionTarget.TransformToDevice;
            int d = (int)Math.Round(2 * raio * m.M11);
            SetWindowRgn(h, CreateRoundRectRgn(0, 0, (int)Math.Round(w.ActualWidth * m.M11) + 1, (int)Math.Round(w.ActualHeight * m.M22) + 1, d, d), true);
        };
        w.SizeChanged += delegate { recorta(); };
        w.SourceInitialized += delegate
        {
            Tenta("vidro", delegate
            {
                if (LeTema("EnableTransparency") == 0) return;
                Acento a = new Acento { Estado = 4 /*acrilico*/, Marcas = 2, Cor = (uint)(tinta.A << 24 | tinta.B << 16 | tinta.G << 8 | tinta.R) };
                IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(a));
                try
                {
                    Marshal.StructureToPtr(a, p, false);
                    Atributo at = new Atributo { Id = 19, Dados = p, Tamanho = Marshal.SizeOf(a) };
                    if (SetWindowCompositionAttribute(new WindowInteropHelper(w).Handle, ref at) != 0) b.Background = Pincel(Color.FromArgb(1, 255, 255, 255)); // quase invisivel, mas pega o clique
                }
                finally { Marshal.FreeHGlobal(p); }
            });
        };
    }

    // ---- pecas visuais, compartilhadas com a Agenda ----
    internal static Color Cor(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
    internal static SolidColorBrush Pincel(Color c) { SolidColorBrush b = new SolidColorBrush(c); b.Freeze(); return b; }
    internal static SolidColorBrush Preto(double a) { return Pincel(Color.FromArgb((byte)Math.Round(a * 255), 0, 0, 0)); }
    internal static SolidColorBrush Branco(double a) { return Pincel(Color.FromArgb((byte)Math.Round(a * 255), 255, 255, 255)); }
    internal static readonly SolidColorBrush Tinta = Pincel(Color.FromRgb(0x1D, 0x1D, 0x1F)), Azul = Pincel(Color.FromRgb(0x0A, 0x84, 0xFF));

    internal static TextBlock Txt(string s, double tam, FontWeight peso, double opacidade = 1)
    {
        return new TextBlock { Text = s ?? "", FontSize = tam, FontWeight = peso, Opacity = opacidade, TextTrimming = TextTrimming.CharacterEllipsis };
    }

    // Borda arredondada com a fonte e a cor de texto do painel.
    internal static Border Moldura()
    {
        Border b = new Border();
        TextElement.SetFontFamily(b, Mac.Fonte); TextElement.SetForeground(b, Tinta); TextElement.SetFontSize(b, 13);
        TextOptions.SetTextFormattingMode(b, TextFormattingMode.Ideal);
        return b;
    }

    // Botao sem o visual do Windows: so fundo, raio e conteudo. Continua respondendo a teclado.
    internal static Button Botao(object conteudo, double raio, Brush fundo, Action clique, string nome)
    {
        FrameworkElementFactory b = new FrameworkElementFactory(typeof(Border));
        b.SetValue(Border.CornerRadiusProperty, new CornerRadius(raio >= 6 ? raio * 1.6 : raio)); // mais arredondado; o WPF limita a metade do lado
        foreach (DependencyProperty p in new[] { Border.BackgroundProperty, Border.BorderBrushProperty, Border.BorderThicknessProperty, Border.PaddingProperty })
            b.SetValue(p, new TemplateBindingExtension(p == Border.BackgroundProperty ? Control.BackgroundProperty : p == Border.BorderBrushProperty ? Control.BorderBrushProperty : p == Border.BorderThicknessProperty ? Control.BorderThicknessProperty : Control.PaddingProperty));
        FrameworkElementFactory c = new FrameworkElementFactory(typeof(ContentPresenter));
        c.SetValue(FrameworkElement.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
        c.SetValue(FrameworkElement.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
        b.AppendChild(c);
        Button x = new Button
        {
            Template = new ControlTemplate(typeof(Button)) { VisualTree = b }, Content = conteudo, Background = fundo ?? Brushes.Transparent,
            BorderThickness = new Thickness(0), Padding = new Thickness(0), Cursor = Cursors.Hand,
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center
        };
        if (clique != null) x.Click += delegate(object s, RoutedEventArgs a) { a.Handled = true; clique(); };
        x.IsEnabledChanged += delegate { x.Opacity = x.IsEnabled ? 1 : 0.35; };
        if (nome != null) AutomationProperties.SetName(x, nome);
        return x;
    }

    // Icones de traco fino, viewBox 24x24 (os mesmos da versao anterior do projeto).
    static readonly Dictionary<string, string> Icones = new Dictionary<string, string>
    {
        { "wifi", "M2.5 9a14 14 0 0 1 19 0M5.5 12.5a9.5 9.5 0 0 1 13 0M8.8 16a5 5 0 0 1 6.4 0M11 19.5a1 1 0 1 0 2 0a1 1 0 1 0 -2 0" },
        { "bluetooth", "M7 7.5l10 9-5 4.5V3l5 4.5-10 9" },
        { "antena", "M10 12a2 2 0 1 0 4 0a2 2 0 1 0 -4 0M7.8 7.8a6 6 0 0 0 0 8.4M16.2 7.8a6 6 0 0 1 0 8.4M4.9 4.9a10 10 0 0 0 0 14.2M19.1 4.9a10 10 0 0 1 0 14.2" },
        { "lua", "M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z" },
        { "contraste", "M3 12a9 9 0 1 0 18 0a9 9 0 1 0 -18 0" },
        { "lampada", "M9 18h6M10 21h4M12 3a6 6 0 0 0-3.5 10.9c.6.5 1 1.2 1 2.1h5c0-.9.4-1.6 1-2.1A6 6 0 0 0 12 3z" },
        { "alto", "M4 9h3l5-4v14l-5-4H4zM16 8.5a5 5 0 0 1 0 7M18.5 6a8.5 8.5 0 0 1 0 12" },
        { "mudo", "M4 9h3l5-4v14l-5-4H4zM16 9l5 6M21 9l-5 6" },
        { "play", "M7 4.5v15l12.5-7.5z" },
        { "pausa", "M8 5v14M16 5v14" },
        { "anterior", "M6 5v14M19 5.5L9 12l10 6.5z" },
        { "proxima", "M18 5v14M5 5.5L15 12 5 18.5z" },
        { "bateria", "M4 7h14a2 2 0 0 1 2 2v6a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V9a2 2 0 0 1 2-2zM22 11v2" },
        { "captura", "M4 8V6a2 2 0 0 1 2-2h2M16 4h2a2 2 0 0 1 2 2v2M20 16v2a2 2 0 0 1-2 2h-2M8 20H6a2 2 0 0 1-2-2v-2M9 12a3 3 0 1 0 6 0a3 3 0 1 0 -6 0" },
        { "cadeado", "M7 11h10a2 2 0 0 1 2 2v6a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2v-6a2 2 0 0 1 2-2zM8 11V7a4 4 0 0 1 8 0v4" },
        { "engrenagem", "M9 12a3 3 0 1 0 6 0a3 3 0 1 0 -6 0M12 2.5v3M12 18.5v3M2.5 12h3M18.5 12h3M5.3 5.3l2.1 2.1M16.6 16.6l2.1 2.1M5.3 18.7l2.1-2.1M16.6 7.4l2.1-2.1" },
        { "energia", "M12 3v8M6.3 6.3a8 8 0 1 0 11.4 0" },
        { "bandeja", "M3 17h18M6 13h12M9 9h6" },
        { "procurar", "M10.5 4.5a6 6 0 1 0 0 12a6 6 0 1 0 0 -12zM15 15l5.5 5.5" },
        { "dock", "M5 15h3.5v3.5H5zM10.25 15h3.5v3.5h-3.5zM15.5 15H19v3.5h-3.5zM3 5.5h18v7H3z" },
        { "grade", "M4 4h6.5v6.5H4zM13.5 4H20v6.5h-6.5zM4 13.5h6.5V20H4zM13.5 13.5H20V20h-6.5z" },
        { "video", "M3 5h18v14H3zM10 9.5v5l4.5-2.5z" },
        { "lista", "M4 6h2M9 6h11M4 12h2M9 12h11M4 18h2M9 18h11" },
        { "info", "M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18zM12 11v6M12 7.5h.01" }
    };

    internal static FrameworkElement Icone(string nome, double tam, Brush cor)
    {
        Canvas c = new Canvas { Width = 24, Height = 24 };
        c.Children.Add(new Forma.Path { Data = Geometry.Parse(Icones[nome]), Stroke = cor, StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round });
        if (nome == "contraste") c.Children.Add(new Forma.Path { Data = Geometry.Parse("M12 3a9 9 0 0 1 0 18z"), Fill = cor });
        return new Viewbox { Width = tam, Height = tam, Child = c };
    }

    // Slider grosso: trilho escuro e preenchimento branco. Mouse, setas e roda.
    sealed class Deslizante : FrameworkElement
    {
        int v; public Action<int> Mudou;
        public Deslizante(int valor, string nome)
        {
            v = valor; Height = 22; Focusable = true; Cursor = Cursors.Hand; VerticalAlignment = VerticalAlignment.Center;
            AutomationProperties.SetName(this, nome);
        }
        protected override void OnRender(DrawingContext d)
        {
            Rect r = new Rect(0, 0, ActualWidth, 22);
            d.PushClip(new RectangleGeometry(r, 11, 11));
            d.DrawRectangle(Preto(0.12), null, r);
            d.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth * v / 100.0, 22));
            d.Pop();
        }
        void Define(double n)
        {
            int novo = (int)Math.Round(Math.Max(0, Math.Min(100, n)));
            if (novo == v) return;
            v = novo; InvalidateVisual();
            if (Mudou != null) Mudou(v);
        }
        void Aqui(MouseEventArgs e) { Define(e.GetPosition(this).X * 100 / ActualWidth); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); CaptureMouse(); Aqui(e); e.Handled = true; }
        protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Aqui(e); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { ReleaseMouseCapture(); e.Handled = true; }
        protected override void OnMouseWheel(MouseWheelEventArgs e) { Define(v + Math.Sign(e.Delta) * 5); e.Handled = true; }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            int p = e.Key == Key.Right || e.Key == Key.Up ? 5 : e.Key == Key.Left || e.Key == Key.Down ? -5 : 0;
            if (p != 0) { Define(v + p); e.Handled = true; }
        }
    }

    internal static StackPanel Pilha(double vao, params UIElement[] filhos)
    {
        StackPanel s = new StackPanel();
        foreach (UIElement f in filhos)
        {
            if (f == null) continue;
            if (s.Children.Count > 0) { FrameworkElement x = (FrameworkElement)f; x.Margin = new Thickness(x.Margin.Left, vao, x.Margin.Right, x.Margin.Bottom); }
            s.Children.Add(f);
        }
        return s;
    }

    internal static DockPanel Linha(FrameworkElement esquerda, FrameworkElement meio, FrameworkElement direita = null)
    {
        DockPanel d = new DockPanel();
        if (esquerda != null) { DockPanel.SetDock(esquerda, System.Windows.Controls.Dock.Left); d.Children.Add(esquerda); }
        if (direita != null) { DockPanel.SetDock(direita, System.Windows.Controls.Dock.Right); d.Children.Add(direita); }
        d.Children.Add(meio);
        return d;
    }

    static Border Modulo(string titulo, UIElement corpo)
    {
        TextBlock t = Txt(titulo, 12, FontWeights.SemiBold, 0.7); t.Margin = new Thickness(0, 0, 0, 6);
        return Cartao(new Thickness(12, 10, 12, 10), Pilha(0, t, corpo));
    }

    internal static Border Cartao(Thickness padding, UIElement filho)
    {
        return new Border { Background = Branco(0.35), CornerRadius = new CornerRadius(16), BorderBrush = Brushes.White, BorderThickness = new Thickness(0.5), Padding = padding, Child = filho };
    }

    static Border Circulo(string icone, double tam, bool ligado)
    {
        FrameworkElement i = Icone(icone, 18, ligado ? Brushes.White : (Brush)Tinta);
        i.HorizontalAlignment = HorizontalAlignment.Center; i.VerticalAlignment = VerticalAlignment.Center;
        return new Border { Width = tam, Height = tam, CornerRadius = new CornerRadius(tam / 2), Background = ligado ? Azul : Preto(0.08), Child = i };
    }

    static FrameworkElement Conexao(string icone, string nome, string sub, bool ligado, Action alterna, string pagina)
    {
        Button c = Botao(Circulo(icone, 34, ligado), 17, null, alterna, nome + T(": ligar ou desligar", ": turn on or off"));
        c.IsEnabled = alterna != null; c.Margin = new Thickness(0, 0, 10, 0);
        TextBlock s = Txt(sub, 11, FontWeights.Normal, 0.6); s.MaxWidth = 100; s.ToolTip = sub;
        Button t = Botao(Pilha(0, Quebra(nome), s), 0, null, delegate { Mac.Abre(pagina); }, T("Abrir ajustes de ", "Open settings for ") + nome);
        t.HorizontalContentAlignment = HorizontalAlignment.Left;
        return Linha(c, t);
    }

    static TextBlock Quebra(string s) { TextBlock t = Txt(s, 13, FontWeights.SemiBold); t.TextWrapping = TextWrapping.Wrap; return t; }

    static Button Bloco(string icone, string nome, string sub, bool ligado, Action clique)
    {
        Border c = Circulo(icone, 30, ligado); c.Margin = new Thickness(0, 0, 10, 0);
        Button b = Botao(Linha(c, Pilha(0, Txt(nome, 11.5, FontWeights.SemiBold), Txt(sub, 11, FontWeights.Normal, 0.6))), 16, Branco(0.35), clique, nome);
        b.BorderBrush = Brushes.White; b.BorderThickness = new Thickness(0.5); b.Padding = new Thickness(10, 7.5, 6, 7.5);
        b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        return b;
    }

    static Button Pequeno(string icone, string nome, Action clique, double tam = 28)
    {
        Button b = Botao(Icone(icone, 18, Tinta), tam == 28 ? 8 : tam / 2, tam == 40 ? Branco(0.8) : null, clique, nome);
        b.Width = b.Height = tam; b.ToolTip = nome;
        return b;
    }

    static void Midia(string chave, Func<Controle.GlobalSystemMediaTransportControlsSession, Windows.Foundation.IAsyncOperation<bool>> f)
    {
        Faz(chave, delegate { Controle.GlobalSystemMediaTransportControlsSession s = Sessao(); if (s != null) Espera(f(s)); });
    }

    static void CliqueBluetooth()
    {
        bool ligado = estado.Bluetooth == true;
        if (PrecisaConfirmar(ligado, estado.Aparelho != null, estado.Wifi == true) && !Confirmado(btPendente, DateTime.Now))
        {
            btPendente = DateTime.Now; Desenha();
            Depois(delegate { btPendente = null; });
            return;
        }
        btPendente = null;
        estado.Bluetooth = !ligado; Desenha();
        Faz("bluetooth", delegate { DefineRadio(Radios.RadioKind.Bluetooth, !ligado); });
    }

    // Passado o prazo do segundo clique, volta ao texto normal.
    static void Depois(Action a)
    {
        DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(JanelaConfirmacao) };
        t.Tick += delegate { t.Stop(); a(); if (janela != null) Desenha(); };
        t.Start();
    }

    static FrameworkElement Painel(Estado e)
    {
        List<UIElement> blocos = new List<UIElement>();

        // conectividade | tres blocos
        List<UIElement> con = new List<UIElement>();
        if (e.Wifi != null)
        {
            bool on = e.Wifi.Value;
            con.Add(Conexao("wifi", "Wi-Fi", !on ? T("Desligado", "Off") : e.Conectado ? T("Conectado", "Connected") : T("Sem conex\u00E3o", "Not connected"), on,
                delegate { estado.Wifi = !on; Desenha(); Faz("wifi", delegate { DefineRadio(Radios.RadioKind.WiFi, !on); }); }, "ms-settings:network-wifi"));
        }
        if (e.Bluetooth != null)
            con.Add(Conexao("bluetooth", "Bluetooth", btPendente != null ? T("Clique de novo", "Click again") : e.Bluetooth == false ? T("Desligado", "Off") : e.Aparelho ?? T("Ligado", "On"), e.Bluetooth.Value, CliqueBluetooth, "ms-settings:bluetooth"));
        con.Add(Conexao("antena", T("Ponto de acesso", "Hotspot"), T("Abrir ajustes", "Open settings"), false, delegate { Mac.Abre("ms-settings:network-mobilehotspot"); }, "ms-settings:network-mobilehotspot"));
        Grid topo = new Grid();
        topo.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.08, GridUnitType.Star) });
        topo.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        topo.ColumnDefinitions.Add(new ColumnDefinition());
        Border conect = Cartao(new Thickness(10), Pilha(8, con.ToArray()));
        StackPanel tiles = Pilha(10,
            Bloco("lua", T("N\u00E3o perturbe", "Do not disturb"), T("Abrir ajustes", "Open settings"), false, delegate { Mac.Abre("ms-settings:notifications"); }),
            Bloco("contraste", T("Modo escuro", "Dark mode"), e.Escuro ? T("Ligado", "On") : T("Desligado", "Off"), e.Escuro,
                delegate { bool novo = !estado.Escuro; estado.Escuro = novo; Desenha(); Faz("tema", delegate { DefineEscuro(novo); }); }),
            Bloco("lampada", T("Luz noturna", "Night light"), T("Abrir ajustes", "Open settings"), false, delegate { Mac.Abre("ms-settings:nightlight"); }));
        Grid.SetColumn(tiles, 2);
        topo.Children.Add(conect); topo.Children.Add(tiles);
        blocos.Add(topo);

        if (e.Monitores.Count > 0)
        {
            List<UIElement> l = new List<UIElement>();
            foreach (Monitor m in e.Monitores)
            {
                Monitor x = m;
                l.Add(Pilha(8, Txt(x.Nome, 11, FontWeights.Normal, 0.7), Controlado(x.Valor, T("Brilho de ", "Brightness of ") + x.Nome, delegate(int v) { x.Valor = v; Pede(x.Id, delegate { DefineBrilho(x.Id, v); }); })));
            }
            blocos.Add(Modulo(T("Tela", "Display"), Pilha(8, l.ToArray())));
        }

        if (e.Volume >= 0)
        {
            Button mudo = Pequeno(e.Mudo ? "mudo" : "alto", e.Mudo ? T("Ativar som", "Unmute") : T("Silenciar", "Mute"),
                delegate { bool novo = !estado.Mudo; estado.Mudo = novo; Desenha(); Faz("mudo", delegate { IVolume v = VolumePadrao(); if (v != null) v.DefineMudo(novo, IntPtr.Zero); }); });
            mudo.Margin = new Thickness(0, 0, 8, 0);
            FrameworkElement vol = Controlado(e.Volume, "Volume", delegate(int n) { estado.Volume = n; Pede("volume", delegate { IVolume v = VolumePadrao(); if (v != null) v.Define(n / 100f, IntPtr.Zero); }); });
            List<UIElement> som = new List<UIElement> { Linha(mudo, vol) };
            Saida atual = e.Saidas.Find(delegate(Saida s) { return s.Padrao; });
            if (atual != null)
            {
                som.Add(Opcao(atual.Nome, saidasAbertas ? "\u25B4" : "\u25BE", delegate { saidasAbertas = !saidasAbertas; Desenha(); }));
                if (saidasAbertas)
                    foreach (Saida s in e.Saidas)
                    {
                        Saida x = s;
                        som.Add(Opcao(x.Nome, x.Padrao ? "\u2713" : "", delegate { saidasAbertas = false; Desenha(); Faz("saida", delegate { DefineSaida(x.Id); }); }));
                    }
            }
            blocos.Add(Modulo(T("Som", "Sound"), Pilha(8, som.ToArray())));
        }

        if (e.Midia != null)
        {
            Faixa f = e.Midia;
            Border capa = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(8), Background = Preto(0.08), Margin = new Thickness(0, 0, 10, 0) };
            if (f.Capa != null) capa.Background = new ImageBrush(f.Capa) { Stretch = Stretch.UniformToFill };
            StackPanel txt = Pilha(0, Txt(string.IsNullOrEmpty(f.Titulo) ? T("Sem t\u00EDtulo", "No title") : f.Titulo, 13, FontWeights.SemiBold), Txt(f.Autor, 11, FontWeights.Normal, 0.6));
            txt.VerticalAlignment = VerticalAlignment.Center;
            Button ant = Pequeno("anterior", T("Faixa anterior", "Previous track"), delegate { Midia("anterior", delegate(Controle.GlobalSystemMediaTransportControlsSession s) { return s.TrySkipPreviousAsync(); }); });
            Button toca = Pequeno(f.Tocando ? "pausa" : "play", f.Tocando ? T("Pausar", "Pause") : T("Tocar", "Play"), delegate { Midia("tocar", delegate(Controle.GlobalSystemMediaTransportControlsSession s) { return s.TryTogglePlayPauseAsync(); }); }, 40);
            Button prox = Pequeno("proxima", T("Pr\u00F3xima faixa", "Next track"), delegate { Midia("proxima", delegate(Controle.GlobalSystemMediaTransportControlsSession s) { return s.TrySkipNextAsync(); }); });
            ant.IsEnabled = f.Anterior; prox.IsEnabled = f.Proxima;
            StackPanel ctrl = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            toca.Margin = new Thickness(14, 0, 14, 0);
            ctrl.Children.Add(ant); ctrl.Children.Add(toca); ctrl.Children.Add(prox);
            blocos.Add(Modulo(T("Tocando agora", "Now playing"), Pilha(8, Linha(capa, txt), ctrl)));
        }

        if (e.Bateria >= 0)
        {
            FrameworkElement i = Icone("bateria", 18, Tinta); i.Margin = new Thickness(0, 0, 8, 0);
            StackPanel cab = new StackPanel { Orientation = Orientation.Horizontal };
            TextBlock pct = Txt(e.Bateria + "%", 20, FontWeights.SemiBold); pct.VerticalAlignment = VerticalAlignment.Center;
            cab.Children.Add(i); cab.Children.Add(pct);
            Grid barra = new Grid { Height = 8 };
            barra.Children.Add(new Border { Background = Preto(0.12), CornerRadius = new CornerRadius(4) });
            barra.Children.Add(new Border { Background = Pincel(CorBateria(e.Bateria)), CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left, Width = (Largura - 44) * e.Bateria / 100 });
            string tempo = e.NaTomada ? T("Na tomada", "Plugged in") : e.Resta > 0 ? FormataTempo(e.Resta) + T(" restantes", " left") : "";
            blocos.Add(Modulo(T("Bateria", "Battery"), Pilha(6, cab, barra, tempo == "" ? null : Txt(tempo, 11, FontWeights.Normal, 0.7))));
        }

        // rodape
        UniformGrid rodape = new UniformGrid { Rows = 1, Margin = new Thickness(0, 2, 0, 2) };
        foreach (Button b in new[] {
            Redondo("bandeja", T("Bandeja do sistema", "System tray"), delegate { Fecha(); Win.Bandeja(); }),
            Redondo("captura", T("Captura de tela", "Screenshot"), delegate { Fecha(); Mac.Abre("ms-screenclip:"); }),
            Redondo("cadeado", T("Bloquear", "Lock"), delegate { Fecha(); LockWorkStation(); }),
            Redondo("engrenagem", T("Ajustes", "Settings"), delegate { Fecha(); Mac.Abre("ms-settings:"); }),
            Redondo("energia", T("Energia", "Power"), delegate { energiaAberta = !energiaAberta; Desenha(); }) })
            rodape.Children.Add(b);
        blocos.Add(rodape);

        if (energiaAberta)
            blocos.Add(Cartao(new Thickness(8), Pilha(2,
                Opcao(T("Suspender", "Sleep"), "", delegate { Fecha(); WinForms.Application.SetSuspendState(WinForms.PowerState.Suspend, false, false); }),
                Opcao(Confirmado(reiniciarPendente, DateTime.Now) ? T("Clique de novo para reiniciar", "Click again to restart") : T("Reiniciar", "Restart"), "",
                    delegate { Desligar(ref reiniciarPendente, "/r /t 0"); }),
                Opcao(Confirmado(desligarPendente, DateTime.Now) ? T("Clique de novo para desligar", "Click again to shut down") : T("Desligar", "Shut down"), "",
                    delegate { Desligar(ref desligarPendente, "/s /t 0"); }))));

        return new Border { Padding = new Thickness(10), Child = Pilha(10, blocos.ToArray()) };
    }

    [DllImport("user32.dll")] static extern bool LockWorkStation();

    // Reiniciar e desligar: o primeiro clique arma, o segundo (em ate 3 s) confirma. Duplo clique rapido nao conta.
    internal static bool Confirma(ref DateTime? pendente)
    {
        if (pendente != null && (DateTime.Now - pendente.Value).TotalMilliseconds < 500) return false;
        if (Confirmado(pendente, DateTime.Now)) return true;
        pendente = DateTime.Now; return false;
    }

    static void Desligar(ref DateTime? pendente, string args)
    {
        DateTime? antes = pendente;
        if (Confirma(ref pendente)) { Fecha(); Mac.Abre("shutdown.exe", args); return; }
        if (pendente == antes) return; // duplo clique: nada muda
        Desenha();
        Depois(delegate { });
    }

    internal static Button Redondo(string icone, string nome, Action clique)
    {
        Button b = Botao(Icone(icone, 20, Tinta), 22, Branco(0.35), clique, nome);
        b.BorderBrush = Brushes.White; b.BorderThickness = new Thickness(0.5); b.Width = b.Height = 44; b.ToolTip = nome;
        b.HorizontalAlignment = HorizontalAlignment.Center;
        return b;
    }

    // Linha de lista (saida de som e menu de energia).
    internal static Button Opcao(string texto, string marca, Action clique)
    {
        TextBlock m = Txt(marca, 11, FontWeights.SemiBold, 0.7); m.Margin = new Thickness(6, 0, 0, 0);
        Button b = Botao(Linha(null, Txt(texto, 12, FontWeights.Normal), m), 8, Branco(0.6), clique, texto);
        b.Padding = new Thickness(8, 6, 8, 6); b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        return b;
    }

    // Slider com a porcentagem ao lado.
    internal static FrameworkElement Controlado(int valor, string nome, Action<int> mudou)
    {
        TextBlock pct = Txt(valor + "%", 11, FontWeights.Normal, 0.7);
        pct.MinWidth = 34; pct.TextAlignment = TextAlignment.Right; pct.VerticalAlignment = VerticalAlignment.Center; pct.Margin = new Thickness(8, 0, 0, 0);
        Deslizante d = new Deslizante(valor, nome);
        d.Mudou = delegate(int v) { pct.Text = v + "%"; mudou(v); };
        return Linha(null, d, pct);
    }

    // ---- testes e prova ----
    public static void Teste()
    {
        DateTime t = new DateTime(2026, 1, 1, 12, 0, 0);
        Mac.Confere(FormataTempo(0) == "" && FormataTempo(3600) == "1 h" && FormataTempo(5400) == "1 h 30 min" && FormataTempo(600) == "10 min", "tempo de bateria");
        Mac.Confere(CorBateria(70) == Cor("#34c759") && CorBateria(69) == Cor("#ffcc00") && CorBateria(39) == Cor("#ff9500") && CorBateria(19) == Cor("#ff3b30"), "cores da bateria na central");
        Mac.Confere(PrecisaConfirmar(true, true, true) && PrecisaConfirmar(true, false, false) && !PrecisaConfirmar(true, false, true) && !PrecisaConfirmar(false, true, false), "quando o Bluetooth pede confirmacao");
        Mac.Confere(!Confirmado(null, t) && Confirmado(t, t.AddSeconds(3)) && !Confirmado(t, t.AddSeconds(3.1)), "segundo clique vale por 3 s");
        foreach (string n in Icones.Keys) Geometry.Parse(Icones[n]);

        // So leitura: mostra o que este computador responde. Nada e alterado.
        Estado e = null;
        Thread th = new Thread(delegate() { e = Le(true); });
        th.Start(); th.Join();
        Console.WriteLine("leitura volume=" + e.Volume + " mudo=" + e.Mudo + " saidas=" + e.Saidas.Count);
        Console.WriteLine("leitura brilho=" + string.Join(", ", e.Monitores.ConvertAll(delegate(Monitor m) { return m.Nome + " " + m.Valor + "%"; }).ToArray()));
        Console.WriteLine("leitura wifi=" + e.Wifi + " conectado=" + e.Conectado + " bluetooth=" + e.Bluetooth + " aparelho=" + (e.Aparelho != null) + " escuro=" + e.Escuro);
        Console.WriteLine("leitura midia=" + (e.Midia == null ? "nenhuma" : "tocando=" + e.Midia.Tocando + " capa=" + (e.Midia.Capa != null)));
        Console.WriteLine("leitura bateria=" + e.Bateria + " na tomada=" + e.NaTomada);
        lock (avisados) foreach (string a in avisados) Console.WriteLine("aviso de leitura: " + a);
        Agenda.Teste();
    }

    public static void Prova(string pasta)
    {
        Estado e = new Estado { Wifi = true, Bluetooth = true, Conectado = true, Aparelho = "Fone Exemplo", Volume = 62, Bateria = 84, Resta = 12600 };
        e.Monitores.Add(new Monitor { Id = "a", Nome = "Tela integrada", Valor = 70 });
        e.Saidas.Add(new Saida { Id = "s", Nome = "Alto-falantes (Exemplo Audio)", Padrao = true });
        e.Midia = new Faixa { Titulo = "M\u00FAsica de exemplo", Autor = "Artista ficticio", Tocando = true, Anterior = true, Proxima = true };
        Border b = Moldura(); b.Width = Largura; b.CornerRadius = new CornerRadius(18);
        b.Background = Pincel(Color.FromArgb(215, 246, 248, 252)); b.Child = Painel(e);
        SobreFundo(b, Path.Combine(pasta, "central.png"));
        Agenda.Prova(pasta);
    }

    // Prova: o painel sobre um fundo colorido, a 120 dpi (o desfoque so existe na janela de verdade).
    internal static void SobreFundo(FrameworkElement painel, string arquivo)
    {
        painel.Margin = new Thickness(16);
        Grid g = new Grid { Background = new LinearGradientBrush(Cor("#5b6ee1"), Cor("#e58fb0"), 45) };
        g.Children.Add(painel);
        Mac.Grava(g, arquivo, 1.25);
    }
}
