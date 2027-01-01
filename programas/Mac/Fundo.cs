using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Rect = System.Windows.Rect;
using WinForms = System.Windows.Forms;

// Fundo de tela em video, em laco e mudo, atras dos icones da area de trabalho. So Media Foundation (IMFMediaEngine),
// que decodifica na placa de video e desenha direto na janela. O caminho do video e a 1a linha de fundo.txt.
static class Fundo
{
    [StructLayout(LayoutKind.Sequential)] struct NRECT { public float L, T, R, B; }

    [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFAttributes // os metodos nao usados so ocupam a posicao certa da vtable
    {
        void P1(); void P2(); void P3(); void P4(); void P5(); void P6(); void P7(); void P8(); void P9(); void P10();
        void P11(); void P12(); void P13(); void P14(); void P15(); void P16(); void P17(); void P18();
        void SetUINT32([In] ref Guid k, uint v);
        void SetUINT64([In] ref Guid k, ulong v);
        void P21(); void P22(); void P23(); void P24();
        void SetUnknown([In] ref Guid k, [MarshalAs(UnmanagedType.IUnknown)] object v);
    }

    [ComImport, Guid("4D645ACE-26AA-4688-9BE1-DF3516990B93"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFMediaEngineClassFactory { void CreateInstance(uint flags, IMFAttributes a, out IMFMediaEngineEx e); }
    [ComImport, Guid("B44392DA-499B-446b-A4CB-005FEAD0E6D5")] class FabricaMidia { }

    [ComImport, Guid("83015ead-b1e6-40d0-a98a-37145ffe1ad1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFMediaEngineEx // IMFMediaEngine (40 metodos) e o comeco do Ex
    {
        void P1(); void P2(); void P3();
        void SetSource([MarshalAs(UnmanagedType.BStr)] string url);
        void P5(); void P6(); void P7(); void P8(); void P9(); void P10(); void P11(); void P12(); void P13();
        [PreserveSig] double GetCurrentTime();
        void SetCurrentTime(double t); void P16(); void P17(); void P18(); void P19(); void P20(); void P21(); void P22(); void P23(); void P24(); void P25(); void P26();
        void SetAutoPlay([MarshalAs(UnmanagedType.Bool)] bool v);
        void P28();
        void SetLoop([MarshalAs(UnmanagedType.Bool)] bool v);
        void Play();
        void Pause();
        void P32();
        void SetMuted([MarshalAs(UnmanagedType.Bool)] bool v);
        void P34(); void P35(); void P36(); void P37();
        void GetNativeVideoSize(out uint w, out uint h);
        void P39();
        void Shutdown();
        void P41(); void P42(); void P43();
        [PreserveSig] int GetStatistics(int qual, ref PROPVARIANT v);
        void UpdateVideoStream([In] ref NRECT origem, [In] ref Win.RECT destino, IntPtr borda);
    }
    [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public ushort Vt, A, B, C; public IntPtr P, P2; }

    [ComImport, Guid("fee7c112-e776-42b5-9bbf-0048524e2bd5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFMediaEngineNotify { [PreserveSig] int EventNotify(uint ev, IntPtr p1, uint p2); }

    // Chega numa thread da Media Foundation: so repassa para a thread da interface.
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public sealed class Aviso : IMFMediaEngineNotify
    {
        readonly IntPtr alvo;
        public Aviso(IntPtr h) { alvo = h; }
        public int EventNotify(uint ev, IntPtr p1, uint p2)
        {
            if (ev == 5 /*erro*/ || ev == 10 /*metadados*/ || ev == 13 /*tocando*/) PostMessage(alvo, 0x8000, (IntPtr)ev, (IntPtr)unchecked((int)p2));
            return 0;
        }
    }

    [ComImport, Guid("9B7E4E00-342C-4106-A19F-4F2704F689F0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ID3D10Multithread { void P1(); void P2(); [PreserveSig] int SetMultithreadProtected([MarshalAs(UnmanagedType.Bool)] bool v); }
    [ComImport, Guid("eb533d5d-2db6-40f8-97a9-494692014f07"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFDXGIDeviceManager { void P1(); void P2(); void P3(); void P4(); void ResetDevice([MarshalAs(UnmanagedType.IUnknown)] object d, uint token); }

    delegate bool EnumProc(IntPtr h, IntPtr l);
    delegate bool MonProc(IntPtr m, IntPtr dc, ref Win.RECT r, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cb; public Win.RECT Tela, Util; public uint F; }
    [DllImport("mfplat.dll", PreserveSig = false)] static extern void MFStartup(uint versao, uint flags);
    [DllImport("mfplat.dll")] static extern int MFShutdown();
    [DllImport("mfplat.dll", PreserveSig = false)] static extern void MFCreateAttributes(out IMFAttributes a, uint n);
    [DllImport("mfplat.dll", PreserveSig = false)] static extern void MFCreateDXGIDeviceManager(out uint token, out IMFDXGIDeviceManager m);
    [DllImport("d3d11.dll", PreserveSig = false)] static extern void D3D11CreateDevice(IntPtr adaptador, int tipo, IntPtr sw, uint flags, IntPtr niveis, uint n, uint sdk, [MarshalAs(UnmanagedType.IUnknown)] out object dev, out int nivel, IntPtr ctx);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr d, string c, string n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string s);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint acao, uint n, StringBuilder s, uint f);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll", SetLastError = true)] static extern bool SetLayeredWindowAttributes(IntPtr h, uint cor, byte alfa, uint f);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr depois, int x, int y, int cx, int cy, uint f);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h, ref Win.RECT p); // so o canto (L,T)
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr r, MonProc f, IntPtr l);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Win.RECT r);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
    [DllImport("wtsapi32.dll")] static extern bool WTSRegisterSessionNotification(IntPtr h, int f);
    [DllImport("wtsapi32.dll")] static extern bool WTSUnRegisterSessionNotification(IntPtr h);

    // Janela oculta de topo: so ela recebe TaskbarCreated, monitores, bloqueio e suspensao (janela filha nao recebe).
    sealed class Sentinela : WinForms.NativeWindow
    {
        readonly uint barraCriada = RegisterWindowMessage("TaskbarCreated");
        protected override void WndProc(ref WinForms.Message m)
        {
            try
            {
                int w = unchecked((int)m.WParam.ToInt64());
                if (m.Msg == 0x8000) Evento(w, m.LParam.ToInt64());
                else if (m.Msg == 0x7E /*monitores*/ || (uint)m.Msg == barraCriada) remontar = DateTime.UtcNow.AddSeconds(2);
                else if (m.Msg == 0x2B1 /*sessao*/ && (w == 7 || w == 8)) { bloqueado = w == 7; Aplicar(); }
                else if (m.Msg == 0x218 /*energia*/ && (w == 4 || w == 7 || w == 0x12)) { suspenso = w == 4; Aplicar(); }
            }
            catch (Exception e) { Desiste(e); }
            base.WndProc(ref m);
        }
    }

    static Sentinela sentinela;
    static WinForms.Timer relogio;
    static WinForms.NativeWindow janela;
    static IMFMediaEngineEx motor;
    static IMFDXGIDeviceManager gerente;
    static object d3d;
    static Aviso aviso;
    static string video;
    static int largura, altura;
    static bool mf, hospedou, coberto, bloqueado, suspenso, tocando = true, falhou;
    static bool economiza, pausaNaBateria; // na bateria e com a opcao ligada: para num quadro, que continua na tela
    static bool comecou; // o primeiro quadro ja saiu: antes disso nao pausa por bateria, senao o fundo ficaria vazio
    static DateTime remontar;
    static DateTime ocultoDesde; // desde quando esta coberto, bloqueado ou suspenso (vazio = visivel)
    static double posicao; // onde o video parou na soltura; aplicado quando chegam os metadados

    static string Escolha { get { return Path.Combine(Mac.Dados, "fundo.txt"); } }
    public static bool Ligado { get { return File.Exists(Escolha); } }

    // Menu do dock: a pessoa aponta um video dela.
    public static void Escolhe()
    {
        using (WinForms.OpenFileDialog d = new WinForms.OpenFileDialog { Filter = "MP4, WebM|*.mp4;*.webm;*.mov;*.m4v;*.wmv;*.mkv" })
        {
            if (d.ShowDialog() != WinForms.DialogResult.OK) return;
            try { File.WriteAllText(Escolha, d.FileName); } catch (Exception e) { Mac.Log("fundo.txt: " + e.Message); return; }
        }
        falhas = 0; Fechar(); novo = true; Abrir();
    }

    public static void Tira()
    {
        try { File.Delete(Escolha); } catch (Exception e) { Mac.Log("fundo.txt: " + e.Message); return; }
        Fechar();
    }

    public static void Abrir()
    {
        if (sentinela != null) return;
        video = Ler(Escolha);
        if (video == null) return;
        LeBateria();
        try
        {
            Sentinelar();
            WTSRegisterSessionNotification(sentinela.Handle, 0);
            relogio = new WinForms.Timer { Interval = 1000 };
            relogio.Tick += delegate { try { Vigia(); } catch (Exception e) { Desiste(e); } };
            relogio.Start();
            Montar();
        }
        catch (Exception e) { Desiste(e); }
    }

    public static void Fechar()
    {
        if (sentinela == null) return;
        if (relogio != null) { relogio.Dispose(); relogio = null; }
        Desmontar();
        WTSUnRegisterSessionNotification(sentinela.Handle);
        sentinela.DestroyHandle(); sentinela = null;
        if (mf) { MFShutdown(); mf = false; }
        if (hospedou) // o Windows nao redesenha sozinho o papel de parede por baixo
        {
            StringBuilder s = new StringBuilder(520);
            if (SystemParametersInfo(0x73, 520, s, 0)) SystemParametersInfo(0x14, 0, s, 0);
        }
        hospedou = coberto = bloqueado = suspenso = false; remontar = ocultoDesde = new DateTime(); posicao = 0;
    }

    static void Sentinelar() { sentinela = new Sentinela(); sentinela.CreateHandle(new WinForms.CreateParams()); }

    static void Desiste(Exception e) 
    {
        Mac.Log("fundo: " + e); falhou = true;
        if (novo) // o video acabou de ser escolhido e nao abriu: avisa em vez de insistir
        {
            novo = false; Fechar(); Tira();
            WinForms.MessageBox.Show(Barra.Pt ? "O Windows n\u00E3o conseguiu tocar este v\u00EDdeo. Tente um MP4 (H.264)." : "Windows could not play this video. Try an MP4 (H.264).", "Visual Mac");
            return;
        }
        if (DateTime.UtcNow - ultima > TimeSpan.FromMinutes(10)) falhas = 0; // falhas espalhadas no tempo nao somam
        ultima = DateTime.UtcNow;
        bool repete = relogio != null && ++falhas <= 3; // placa de video reiniciando: tenta mais tres vezes
        Fechar();
        if (!repete) return;
        WinForms.Timer t = new WinForms.Timer { Interval = 30000 };
        t.Tick += delegate { t.Dispose(); Abrir(); };
        t.Start();
    }
    static int falhas;
    static bool novo;
    static DateTime ultima;

    // Uma vez por segundo: refaz o que o Explorer destruiu, pausa quando ninguem ve a area de trabalho e solta o video apos 20 s.
    static void Vigia()
    {
        bool c = TudoCoberto();
        bool b = Economiza(pausaNaBateria, WinForms.SystemInformation.PowerStatus.PowerLineStatus);
        if (c != coberto || b != economiza) { coberto = c; economiza = b; Aplicar(); }
        DateTime agora = DateTime.UtcNow; // depois do Aplicar: descobriu, remonta neste mesmo tique
        if (motor != null && Soltar(Oculto(), ocultoDesde, agora)) Solta();
        if (Oculto()) return; // escondido: espera; remonta quando descobrir ou desbloquear
        if (remontar != new DateTime()) { if (agora < remontar) return; remontar = new DateTime(); Montar(); }
        else if (janela == null || !IsWindow(janela.Handle)) Montar();
    }

    static bool Oculto() { return coberto || bloqueado || suspenso; }

    static void Aplicar()
    {
        bool oculto = Oculto();
        if (!oculto && ocultoDesde != new DateTime() && motor == null) remontar = DateTime.UtcNow; // soltado: o Vigia remonta
        if (oculto && ocultoDesde == new DateTime()) ocultoDesde = DateTime.UtcNow;
        if (!oculto) ocultoDesde = new DateTime();
        bool toca = !oculto && !(economiza && comecou);
        if (motor == null || toca == tocando) return;
        tocando = toca;
        if (toca) motor.Play(); else motor.Pause();
    }

    // Escondido ha 20 s: solta motor, dispositivo e janela, guardando onde o video parou.
    static void Solta()
    {
        posicao = motor.GetCurrentTime();
        Desmontar();
    }

    static void Evento(int ev, long hr)
    {
        if (motor == null) return;
        if (ev == 5) throw new COMException("erro da Media Engine em " + video, (int)hr);
        if (ev == 10 && posicao > 0) { motor.SetCurrentTime(posicao); posicao = 0; } // remontado depois da soltura: volta onde parou
        uint w, h; motor.GetNativeVideoSize(out w, out h);
        if (w == 0 || h == 0) return;
        Rect c = Corte(w, h, largura, altura);
        NRECT o = new NRECT { L = (float)(c.Left / w), T = (float)(c.Top / h), R = (float)(c.Right / w), B = (float)(c.Bottom / h) };
        Win.RECT d = new Win.RECT { R = largura, B = altura };
        motor.UpdateVideoStream(ref o, ref d, IntPtr.Zero);
        if (ev != 13) return;
        novo = false; comecou = true;
        if (!tocando) motor.Pause(); // o autoplay comecou depois de um pedido de pausa
        else Aplicar(); // na bateria, para aqui
    }

    static void Montar()
    {
        Desmontar();
        IntPtr pai, depois;
        if (!Hospedeiro(out pai, out depois)) return; // Explorer ainda abrindo: o relogio tenta de novo
        Win.RECT o = new Win.RECT { L = GetSystemMetrics(76), T = GetSystemMetrics(77) };
        ScreenToClient(pai, ref o);
        hospedou = true;
        Tocar(pai, depois, o.L, o.T, GetSystemMetrics(78), GetSystemMetrics(79));
    }

    // Onde pendurar a janela. Windows 11 24H2+: os icones e o WorkerW sao filhos do Progman; antes, o WorkerW e de topo.
    // So pede a criacao (0x052C) se ainda nao houver: repetir o pedido faz o Explorer recriar o WorkerW em laco.
    static bool Hospedeiro(out IntPtr pai, out IntPtr depois)
    {
        pai = depois = IntPtr.Zero;
        IntPtr progman = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null), r;
        if (progman == IntPtr.Zero) return false;
        if (Procura(progman, out pai, out depois)) return true;
        SendMessageTimeout(progman, 0x052C, (IntPtr)0xD, (IntPtr)1, 0, 1000, out r);
        return Procura(progman, out pai, out depois);
    }

    static bool Procura(IntPtr progman, out IntPtr pai, out IntPtr depois)
    {
        pai = depois = IntPtr.Zero;
        IntPtr icones = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (icones != IntPtr.Zero && FindWindowEx(progman, IntPtr.Zero, "WorkerW", null) != IntPtr.Zero)
        {
            pai = progman; depois = icones; // logo abaixo dos icones, acima do WorkerW
            return true;
        }
        IntPtr achou = IntPtr.Zero;
        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            if (h == progman || FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) == IntPtr.Zero) return true;
            achou = FindWindowEx(IntPtr.Zero, h, "WorkerW", null); return false;
        }, IntPtr.Zero);
        pai = achou;
        return pai != IntPtr.Zero;
    }

    static void Tocar(IntPtr pai, IntPtr depois, int x, int y, int w, int h)
    {
        largura = w; altura = h; tocando = true; comecou = false;
        janela = new WinForms.NativeWindow();
        janela.CreateHandle(new WinForms.CreateParams { Parent = pai, X = x, Y = y, Width = w, Height = h, Style = 0x50000000 /*filha, visivel*/, ExStyle = 0x08080000 /*layered, sem ativar*/ });
        if (!SetLayeredWindowAttributes(janela.Handle, 0, 255, 2)) throw new System.ComponentModel.Win32Exception();
        if (depois != IntPtr.Zero) SetWindowPos(janela.Handle, depois, 0, 0, 0, 0, 0x13 /*sem mover, redimensionar ou ativar*/);

        if (!mf) { MFStartup(0x20070, 0); mf = true; }
        int nivel;
        D3D11CreateDevice(IntPtr.Zero, 1 /*hardware*/, IntPtr.Zero, 0x820 /*video, BGRA*/, IntPtr.Zero, 0, 7, out d3d, out nivel, IntPtr.Zero);
        ((ID3D10Multithread)d3d).SetMultithreadProtected(true);
        uint token; MFCreateDXGIDeviceManager(out token, out gerente);
        gerente.ResetDevice(d3d, token);

        IMFAttributes a; MFCreateAttributes(out a, 4);
        Guid callback = new Guid("c60381b8-83a4-41f8-a3d0-de05076849a9"), dxgi = new Guid("065702da-1094-486d-8617-ee7cc4ee4648");
        Guid hwnd = new Guid("d988879b-67c9-4d92-baa7-6eadd446039d"), formato = new Guid("5066893c-8cf9-42bc-8b8a-472212e52726");
        aviso = new Aviso(sentinela.Handle);
        a.SetUnknown(ref callback, aviso);
        a.SetUnknown(ref dxgi, gerente);
        a.SetUINT64(ref hwnd, (ulong)janela.Handle.ToInt64());
        a.SetUINT32(ref formato, 87 /*B8G8R8A8*/);
        object fabrica = new FabricaMidia();
        try { ((IMFMediaEngineClassFactory)fabrica).CreateInstance(4 /*sempre mudo*/, a, out motor); }
        finally { Marshal.ReleaseComObject(fabrica); Marshal.ReleaseComObject(a); }
        motor.SetMuted(true);
        motor.SetLoop(true);
        motor.SetAutoPlay(true);
        motor.SetSource(video);
        Aplicar(); // refeito enquanto estava coberto ou bloqueado continua pausado
    }

    static void Desmontar()
    {
        try
        {
            if (motor != null) { motor.Shutdown(); Marshal.ReleaseComObject(motor); }
            if (gerente != null) Marshal.ReleaseComObject(gerente);
            if (d3d != null) Marshal.ReleaseComObject(d3d);
        }
        catch (Exception e) { Mac.Log("fundo, ao liberar: " + e.Message); }
        motor = null; gerente = null; d3d = null; aviso = null;
        if (janela != null) { if (IsWindow(janela.Handle)) janela.DestroyHandle(); janela = null; } // se o Explorer destruiu, o handle ja saiu
    }

    // Cada monitor tem uma janela maximizada ou em tela cheia por cima?
    static bool TudoCoberto()
    {
        bool tudo = true;
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr m, IntPtr dc, ref Win.RECT r, IntPtr l)
        {
            MONITORINFO i = new MONITORINFO(); i.cb = Marshal.SizeOf(i);
            if (GetMonitorInfo(m, ref i)) tudo = Coberto(i.Util);
            return tudo;
        }, IntPtr.Zero);
        return tudo;
    }

    static bool Coberto(Win.RECT u)
    {
        bool achou = false;
        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            Win.RECT r; int oculta;
            if (!IsWindowVisible(h) || Win.IsIconic(h) || !GetWindowRect(h, out r) || r.L > u.L || r.T > u.T || r.R < u.R || r.B < u.B) return true;
            if ((GetLong(h, -20).ToInt64() & 0x80000A0) != 0) return true; // enfeites e sobreposicoes (transparente, ferramenta, sem ativar)
            if (DwmGetWindowAttribute(h, 14, out oculta, 4) == 0 && oculta != 0) return true;
            StringBuilder s = new StringBuilder(64); GetClassName(h, s, 64);
            string c = s.ToString();
            achou = c != "Progman" && c != "WorkerW" && c != "Shell_TrayWnd";
            return !achou;
        }, IntPtr.Zero);
        return achou;
    }

    // ---- funcoes puras (testadas em Teste) ----

    // Pedaco do video (em pixels) que, ampliado, cobre o destino inteiro sem deformar, centralizado.
    public static Rect Corte(double vw, double vh, double dw, double dh)
    {
        double e = Math.Max(dw / vw, dh / vh), w = dw / e, h = dh / e;
        return new Rect((vw - w) / 2, (vh - h) / 2, w, h);
    }

    // Escondido desde 'desde' ha 20 s seguidos ou mais: hora de soltar o video.
    public static bool Soltar(bool oculto, DateTime desde, DateTime agora)
    {
        return oculto && desde != new DateTime() && agora - desde >= TimeSpan.FromSeconds(20);
    }

    public static bool Economiza(bool opcao, WinForms.PowerLineStatus tomada) { return opcao && tomada == WinForms.PowerLineStatus.Offline; }

    // Partida e troca da opcao nos Ajustes: o Vigia aplica em ate 1 s.
    public static void LeBateria() { pausaNaBateria = Ajustes.Ligado("video-pausa-bateria"); }

    // 1a linha do arquivo, se apontar para um arquivo que existe; senao null.
    static string Ler(string arquivo)
    {
        try
        {
            if (!File.Exists(arquivo)) return null;
            string[] l = File.ReadAllLines(arquivo);
            string v = l.Length == 0 ? "" : l[0].Trim().Trim('"');
            return File.Exists(v) ? v : null;
        }
        catch (Exception e) { Mac.Log("fundo.txt: " + e.Message); return null; }
    }

    public static void Teste()
    {
        Mac.Confere(Corte(5760, 1080, 1920, 1080) == new Rect(1920, 0, 1920, 1080), "fundo: corte 5760x1080 em 1920x1080");
        Rect c = Corte(5760, 1080, 1366, 768);
        Mac.Confere(Math.Abs(c.Width - 1920.9375) < 0.001 && Math.Abs(c.X - 1919.53125) < 0.001 && c.Y == 0 && c.Height == 1080, "fundo: corte 5760x1080 em 1366x768");
        Mac.Confere(Corte(1000, 1000, 1000, 500) == new Rect(0, 250, 1000, 500), "fundo: corte em cima e embaixo");
        string f = Path.GetTempFileName();
        Mac.Confere(Ler(f) == null, "fundo: fundo.txt vazio");
        File.WriteAllText(f, "C:\\nao\\existe.webm");
        Mac.Confere(Ler(f) == null, "fundo: caminho inexistente");
        File.WriteAllText(f, "\"" + f + "\"\r\noutra linha");
        Mac.Confere(Ler(f) == f, "fundo: primeira linha, com aspas");
        File.Delete(f);
        Mac.Confere(Ler(f) == null, "fundo: sem fundo.txt");
        DateTime t0 = new DateTime(2026, 1, 1, 12, 0, 0);
        Mac.Confere(!Soltar(false, t0, t0.AddMinutes(5)), "fundo: visivel nao solta");
        Mac.Confere(!Soltar(true, new DateTime(), t0.AddMinutes(5)), "fundo: escondido sem inicio nao solta");
        Mac.Confere(!Soltar(true, t0, t0.AddSeconds(19)), "fundo: 19 s escondido nao solta");
        Mac.Confere(Soltar(true, t0, t0.AddSeconds(20)), "fundo: 20 s escondido solta");
        Mac.Confere(Economiza(true, WinForms.PowerLineStatus.Offline) && !Economiza(false, WinForms.PowerLineStatus.Offline), "fundo: na bateria pausa so com a opcao ligada");
        Mac.Confere(!Economiza(true, WinForms.PowerLineStatus.Online) && !Economiza(true, WinForms.PowerLineStatus.Unknown), "fundo: na tomada ou sem saber, toca");
    }

    // --fundo-teste: toca numa janela comum de 960x540, sem ativar, por 8 s. Sai com 0 se o video andou.
    // Com --bateria no fim, finge que esta sem tomada: sai com 0 se ele parou logo no comeco, com um quadro na tela.
    public static int Prova(string arquivo, bool bateria)
    {
        double tempo = 0; long quadros = 0;
        video = Path.GetFullPath(arquivo); falhou = false; economiza = bateria;
        WinForms.NativeWindow teste = new WinForms.NativeWindow();
        try
        {
            if (!File.Exists(video)) throw new FileNotFoundException(video);
            teste.CreateHandle(new WinForms.CreateParams { Caption = "Mac: teste do fundo", X = 40, Y = 40, Width = 960, Height = 540, Style = unchecked((int)0x92000000) /*popup, visivel, recorta filhas*/, ExStyle = 0x08000000 /*sem ativar*/ });
            Sentinelar();
            Tocar(teste.Handle, IntPtr.Zero, 0, 0, 960, 540);
            Stopwatch s = Stopwatch.StartNew();
            using (WinForms.Timer t = new WinForms.Timer { Interval = 100 })
            {
                t.Tick += delegate { if (falhou || s.ElapsedMilliseconds >= 8000) WinForms.Application.ExitThread(); };
                t.Start();
                WinForms.Application.Run();
            }
            if (motor != null)
            {
                tempo = motor.GetCurrentTime();
                PROPVARIANT v = new PROPVARIANT();
                if (motor.GetStatistics(0 /*quadros apresentados*/, ref v) == 0) quadros = v.P.ToInt64() & 0xFFFFFFFFL;
            }
        }
        catch (Exception e) { Desiste(e); }
        finally { Fechar(); if (teste.Handle != IntPtr.Zero) teste.DestroyHandle(); }
        bool ok = !falhou && quadros > 0 && (bateria ? tempo < 1 : tempo > 1);
        string r = "fundo-teste" + (bateria ? " (bateria)" : "") + ": CPU " + Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds.ToString("0.00") + " s, tempo do video " + tempo.ToString("0.00") + " s, quadros apresentados " + quadros + (ok ? ", ok" : ", FALHA (ver mac.log)");
        Console.WriteLine(r); Mac.Log(r);
        return ok ? 0 : 1;
    }
}
