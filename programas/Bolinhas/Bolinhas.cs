using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// Botoes estilo macOS sobre os botoes nativos de min/max/fechar. Sem injecao de codigo.
static class Bol
{
    static readonly string Dir = AppDomain.CurrentDomain.BaseDirectory;
    const string MxName = @"Local\BolinhasInstancia";
    const string EvName = @"Local\BolinhasSair";
    const uint WM_TIMER = 0x113, WM_SYSCOMMAND = 0x112, WM_MOUSEACTIVATE = 0x21, WM_MOUSEMOVE = 0x200;
    const uint WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202, WM_MOUSELEAVE = 0x2A3, WM_APP = 0x8000;
    const uint WM_GETTITLEBARINFOEX = 0x33F;
    const uint SC_CLOSE = 0xF060, SC_MINIMIZE = 0xF020, SC_MAXIMIZE = 0xF030, SC_RESTORE = 0xF120;
    const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
    const int WS_CAPTION = 0xC00000, WS_SYSMENU = 0x80000, WS_EX_TOOLWINDOW = 0x80;
    const int WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x8000000, STATE_INVISIBLE = 0x8000;
    const uint WS_POPUP = 0x80000000;

    delegate bool EnumProc(IntPtr h, IntPtr l);
    delegate IntPtr WndProcDel(IntPtr h, uint m, IntPtr w, IntPtr l);
    delegate void WinEvDel(IntPtr hk, uint ev, IntPtr h, int idO, int idC, uint th, uint tm);

    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public POINT pt; }
    [StructLayout(LayoutKind.Sequential)] struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAPINFOHEADER { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAPINFO { public BITMAPINFOHEADER bmiHeader; public uint bmiColors; }
    [StructLayout(LayoutKind.Sequential)] struct TBI { public int cb; public RECT rcTitle; public int s0, s1, s2, s3, s4, s5; public RECT r0, r1, r2, r3, r4, r5; }
    [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cb; public RECT rcM, rcW; public uint f; }
    [StructLayout(LayoutKind.Sequential)] struct TME { public int cb; public uint flags; public IntPtr hwnd; public uint hover; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WNDCLASS { public uint style; public WndProcDel lpfn; public int cbC, cbW; public IntPtr hInst, hIcon, hCur, hbr; public string menu, cls; }

    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint fl, uint to, out IntPtr res);
    [DllImport("user32.dll", SetLastError = true)] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref POINT pd, ref SIZE sz, IntPtr src, ref POINT ps, uint key, ref BLENDFUNCTION bf, uint flags);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int c);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool KillTimer(IntPtr h, IntPtr id);
    [DllImport("user32.dll")] static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, IntPtr p);
    [DllImport("user32.dll")] static extern bool TrackMouseEvent(ref TME t);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, WinEvDel f, uint pid, uint tid, uint fl);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClass(ref WNDCLASS wc);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowEx(uint ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr p);
    [DllImport("user32.dll")] static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG m);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG m);
    [DllImport("user32.dll")] static extern void PostQuitMessage(int c);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);
    [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc, int x, int y);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO bi, uint usage, out IntPtr bits, IntPtr sec, uint off);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint acc, bool inh, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, uint f, StringBuilder sb, ref int n);
    [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr h, uint acc, out IntPtr tok);
    [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr tok, int cls, out int info, int len, out int ret);
    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] static extern int DwmGetInt(IntPtr h, uint a, out int v, int sz);
    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] static extern int DwmGetRect(IntPtr h, uint a, out RECT v, int sz);

    [StructLayout(LayoutKind.Sequential)] struct RAWDEV { public ushort Page, Usage; public uint Flags; public IntPtr H; }
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint c);
    [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr i, IntPtr n);
    [DllImport("user32.dll")] static extern IntPtr SetCapture(IntPtr h);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint a, uint b, out int v, uint f);
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(ref RAWDEV d, uint n, int cb);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, [Out] byte[] buf, ref uint cb, uint hdr);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int t, out uint x, out uint y);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    [DllImport("dwmapi.dll")] static extern int DwmEnableMMCSS(bool on);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int cb);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alfa, uint f);
    [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h, out uint key, out byte alfa, out uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string n, IntPtr v);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h, string n);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr pai, IntPtr dep, string cls, string nome);
    delegate IntPtr HookProc(int n, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, HookProc f, IntPtr mod, uint th);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern uint SendInput(uint n, IntPtr p, int cb);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int sw, int sh, uint op);

    sealed class Tgt
    {
        public IntPtr H; public uint Pid; public string Exe = "?", Cls = "", Metodo = "nenhum", Skip;
        public Rectangle Area = Rectangle.Empty; public Rectangle[] Btn = new Rectangle[3]; public uint Dpi = 96; public RECT Win; public bool Max, Ocupada; public bool[] Has;
    }
    sealed class Ov
    {
        public IntPtr H, T; public Rectangle Area; public RECT Win; public float S = 1; public Color Bg; public bool Max;
        public bool Focus, Hover, Shown; public int Press = -1; public string Key = "";
        public bool Loja; // app da Loja translucido: as bolinhas ficam em cima dos botoes nativos
        public bool[] Has = { true, true, true }; // slots: vermelho, amarelo, verde
    }

    static IntPtr mainW;
    static bool pending;
    static WndProcDel wndDel;
    static WinEvDel evDel;
    static readonly List<IntPtr> hooks = new List<IntPtr>();
    static readonly Dictionary<IntPtr, Ov> ovs = new Dictionary<IntPtr, Ov>();
    static readonly Dictionary<IntPtr, Color> bgCache = new Dictionary<IntPtr, Color>();
    static IntPtr prevFg;
    static EventWaitHandle sairEv;
    static uint soPid;          // --so PID: overlays so nesse processo (testes)
    static bool menuDesktop;    // --menu-desktop: deixa o menu do botao direito na area de trabalho
    static bool menuIniciar;    // --menu-iniciar: a tecla Windows sozinha volta a abrir o Iniciar
    static bool forcarAnim;     // --animar: ignora o ajuste "efeitos de animacao" do Windows
    static uint myPid;
    static readonly Color[] Cols = { Color.FromArgb(255, 95, 87), Color.FromArgb(254, 188, 46), Color.FromArgb(40, 200, 64) };
    static readonly Color Gray = Color.FromArgb(201, 201, 203);

    [DllImport("kernel32.dll")] static extern bool SetProcessShutdownParameters(uint nivel, uint f);
    static int Main(string[] a)
    {
        SetProcessShutdownParameters(0x100, 0); // o Windows fecha os programas por ordem de nivel: por ultimo (0x100), um reinicio cancelado no meio nao chega aqui
        if (Array.IndexOf(a, "--sair") >= 0)
        {
            try { using (EventWaitHandle ev = EventWaitHandle.OpenExisting(EvName)) ev.Set(); return 0; }
            catch { return 1; } // nao estava rodando
        }
        if (Array.IndexOf(a, "--listar") >= 0) return Listar();
        if (Array.IndexOf(a, "--teste") >= 0) return Teste();
        forcarAnim = Array.IndexOf(a, "--animar") >= 0;
        menuDesktop = Array.IndexOf(a, "--menu-desktop") >= 0;
        menuIniciar = Array.IndexOf(a, "--menu-iniciar") >= 0;
        int iso = Array.IndexOf(a, "--so");
        if (iso >= 0 && iso + 1 < a.Length) uint.TryParse(a[iso + 1], out soPid);
        bool created;
        using (Mutex mx = new Mutex(true, MxName, out created))
        {
            if (!created) return 0;
            // criado antes de tudo: um --sair durante a partida fica sinalizado e vale assim que a janela existir
            sairEv = new EventWaitHandle(false, EventResetMode.AutoReset, EvName);
            try { Run(); } catch (Exception e) { Log(e.ToString()); }
        }
        return 0;
    }

    static void Run()
    {
        myPid = (uint)Process.GetCurrentProcess().Id;
        Thread.CurrentThread.Priority = ThreadPriority.Highest; // quase sempre dormindo; precisa acompanhar o arrasto
        wndDel = Wnd;
        WNDCLASS wc = new WNDCLASS();
        wc.lpfn = wndDel; wc.cls = "BolinhasOverlay"; wc.hCur = LoadCursor(IntPtr.Zero, (IntPtr)32512); wc.hInst = GetModuleHandle(null);
        RegisterClass(ref wc);
        mainW = CreateWindowEx(0, "BolinhasOverlay", "Bolinhas", 0, 0, 0, 0, 0, new IntPtr(-3), IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero);

        evDel = OnEvent;
        uint[] rs = { 3, 3, 0xA, 0xB, 0x16, 0x17, 0x8001, 0x8004, 0x800B, 0x800B, 0x8017, 0x8018 };
        for (int i = 0; i < rs.Length; i += 2)
            hooks.Add(SetWinEventHook(rs[i], rs[i + 1], IntPtr.Zero, evDel, 0, 0, 2 /*SKIPOWNPROCESS*/));

        RAWDEV rd = new RAWDEV();
        rd.Page = 1; rd.Usage = 6; rd.Flags = 0x100 /*RIDEV_INPUTSINK*/; rd.H = mainW;
        if (!RegisterRawInputDevices(ref rd, 1, Marshal.SizeOf(typeof(RAWDEV)))) Log("raw input nao registrado");

        Thread th = new Thread(delegate() { sairEv.WaitOne(); PostMessage(mainW, WM_APP + 1, IntPtr.Zero, IntPtr.Zero); });
        th.IsBackground = true;
        th.Start();

        RecuperaPerdidas();
        Gpu.Inicia();
        if (!RegisterHotKey(mainW, 1, 0x4008 /*WIN|NOREPEAT*/, 'D')) SetTimer(mainW, (IntPtr)6, 5000, IntPtr.Zero);
        Mesa();
        if (!menuIniciar && soPid == 0) TeclaWin.Inicia();
        SetTimer(mainW, (IntPtr)2, 3000, IntPtr.Zero); // varredura de seguranca
        Refresh();
        MSG m;
        while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref m);
            DispatchMessage(ref m);
        }
    }

    static void OnEvent(IntPtr hk, uint ev, IntPtr h, int idO, int idC, uint th, uint tm)
    {
        try
        {
            if (ev == 0x8004) { if (h == GetDesktopWindow()) FixZ(); return; } // ordem Z de topo mudou (vem com OBJID_CLIENT)
            if (idO != 0) return;
            if (ev == 0x8001) semBotoes.Remove(h);
            if (ev == 0x17 && prontas.ContainsKey(h)) { Volta(h); return; }
            if (ev == 0x8001 && prontas.ContainsKey(h)) { Estado x; prontas.TryRemove(h, out x); Gpu.Envia(delegate { Gpu.Esquece(h); }); }
            Ov o;
            bool nosso = ovs.TryGetValue(h, out o);
            if (nosso)
            {
                if (ev == 0x8001 || ev == 0x8003) { Drop(h); return; }
                if (ev == 0x16) { Hide(o); return; }
                if (ev == 0x800B && Follow(o)) return;
                if (ev == 3) Place(o);
            }
            else if (ev == 0x800B || ev == 0x8001 || ev == 0x8003 || GetAncestor(h, 2) != h) return;
            Agendar();
        }
        catch (Exception e) { Log("evento: " + e); }
    }

    static void Agendar() { if (!pending) { pending = true; SetTimer(mainW, (IntPtr)1, 15, IntPtr.Zero); } }

    static void FixZ() { foreach (Ov o in new List<Ov>(ovs.Values)) if (o.Shown) Place(o); }

    static void Hide(Ov o) { ShowWindow(o.H, 0); o.Shown = false; o.Key = ""; }

    static void Drop(IntPtr t)
    {
        Ov o;
        if (ovs.TryGetValue(t, out o)) { ovs.Remove(t); DestroyWindow(o.H); }
        bgCache.Remove(t); ncCache.Remove(t); procCache.Remove(t);
    }

    // Arrasto: desloca a overlay na hora (ancorada no canto superior direito). true = nada mais a fazer.
    static bool Follow(Ov o)
    {
        if (!o.Shown || IsIconic(o.T) || IsZoomed(o.T) != o.Max) return false;
        RECT r;
        if (!GetWindowRect(o.T, out r)) return false;
        int dx = r.R - o.Win.R, dy = r.T - o.Win.T;
        bool mesmo = r.R - r.L == o.Win.R - o.Win.L && r.B - r.T == o.Win.B - o.Win.T;
        o.Win = r;
        if (dx != 0 || dy != 0)
        {
            o.Area.Offset(dx, dy);
            SetWindowPos(o.H, IntPtr.Zero, o.Area.Left, o.Area.Top, 0, 0, 0x215 /*NOSIZE|NOZORDER|NOACTIVATE|NOOWNERZORDER*/);
            o.Key = Chave(o);
        }
        return mesmo && DpiMon(o.T) == (uint)Math.Round(o.S * 96);
    }

    static bool Top(IntPtr h) { return (GetWindowLong(h, GWL_EXSTYLE) & 8) != 0; }

    // Overlay SEM dono: dono de outro processo anexa as filas de entrada (um programa travado trava os outros).
    // A ordem Z e mantida aqui: logo acima do alvo, so mexendo se algo visivel ficou entre os dois.
    static void Place(Ov o)
    {
        if (Acima(o)) return;
        const uint F = 0x213; // NOSIZE|NOMOVE|NOACTIVATE|NOOWNERZORDER
        bool tt = Top(o.T);
        if (Top(o.H) != tt) SetWindowPos(o.H, (IntPtr)(tt ? -1 : -2), 0, 0, 0, 0, F);
        IntPtr prev = GetWindow(o.T, 3);
        if (prev == o.H) return;
        if (prev != IntPtr.Zero && Top(prev) && !tt) prev = IntPtr.Zero; // HWND_TOP: topo das nao-topmost
        SetWindowPos(o.H, prev, 0, 0, 0, 0, F);
        if (prev == IntPtr.Zero && !tt && !Acima(o)) // HWND_TOP pode ser recusado a quem nao esta em primeiro plano
        {
            SetWindowPos(o.H, (IntPtr)(-1), 0, 0, 0, 0, F);
            SetWindowPos(o.H, (IntPtr)(-2), 0, 0, 0, 0, F);
        }
    }

    // A overlay esta acima do alvo, sem outra janela visivel entre os dois?
    static bool Acima(Ov o)
    {
        IntPtr w = o.T;
        for (int i = 0; i < 40; i++)
        {
            w = GetWindow(w, 3 /*GW_HWNDPREV*/);
            if (w == IntPtr.Zero) return false;
            if (w == o.H) return true;
            RECT r;
            if (IsWindowVisible(w) && GetWindowRect(w, out r) && Rectangle.FromLTRB(r.L, r.T, r.R, r.B).IntersectsWith(o.Area)) return false;
        }
        return false;
    }

    static IntPtr Wnd(IntPtr h, uint msg, IntPtr w, IntPtr l)
    {
        try
        {
            if (h == mainW)
            {
                if (msg == WM_TIMER)
                {
                    if (w == (IntPtr)1) { KillTimer(h, w); pending = false; Refresh(); }
                    else if (w == (IntPtr)2) { bgCache.Clear(); Refresh(); Mesa(); } // rele tambem as cores (tema, pintura tardia)
                    else if (w == (IntPtr)5) // cao de guarda: nenhuma janela fica escondida, mesmo se a animacao falhar
                    {
                        KillTimer(h, w);
                        foreach (IntPtr v in voltando) Revelar(v);
                        voltando.Clear(); Refresh();
                    }
                    else if (w == (IntPtr)6) { if (RegisterHotKey(mainW, 1, 0x4008, 'D')) KillTimer(h, w); }
                    else if (w == (IntPtr)4 || w == (IntPtr)7) { KillTimer(h, w); Refresh(); }
                    else if (w == (IntPtr)3) { KillTimer(h, w); bgCache.Clear(); Refresh(); }
                    return IntPtr.Zero;
                }
                if (msg == WM_APP + 1) { Shutdown(); return IntPtr.Zero; }
                if (msg == WM_APP + 2) { Ov m; if (ovs.TryGetValue(w, out m)) Hide(m); return IntPtr.Zero; }
                if (msg == WM_APP + 3) { voltando.Remove(w); Refresh(); bolinhasProntas.Set(); return IntPtr.Zero; }
                if (msg == 0x312 /*WM_HOTKEY*/) { WinD(); return IntPtr.Zero; }
                if (msg == 0xFF /*WM_INPUT*/) Tecla(l);
            }
            if (h == mesaW) switch (msg)
            {
                case WM_MOUSEACTIVATE: return (IntPtr)3;
                case WM_LBUTTONDOWN: SetForegroundWindow(FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null)); return IntPtr.Zero; // fecha menus abertos, como antes
                case 0x7B: case 0x204: case 0x205: case 0x206: return IntPtr.Zero; // menu de contexto e botao direito
            }
            Ov o = null;
            foreach (Ov x in ovs.Values) if (x.H == h) { o = x; break; }
            if (o != null)
            {
                switch (msg)
                {
                    case WM_MOUSEACTIVATE: return (IntPtr)3; // MA_NOACTIVATE
                    case WM_MOUSEMOVE:
                        if (!o.Hover) { o.Hover = true; Track(h); Draw(o); }
                        return IntPtr.Zero;
                    case WM_MOUSELEAVE: // nao zera Press: o clique so se cancela ao soltar fora
                        o.Hover = false; Draw(o);
                        return IntPtr.Zero;
                    case WM_LBUTTONDOWN:
                        o.Press = Hit(o, l);
                        if (o.Press >= 0) SetCapture(h);
                        return IntPtr.Zero;
                    case WM_LBUTTONUP:
                        {
                            int k = Hit(o, l), p = o.Press;
                            o.Press = -1;
                            ReleaseCapture();
                            if (k >= 0 && k == p) Act(o, k);
                            return IntPtr.Zero;
                        }
                }
            }
        }
        catch (Exception e) { Log("wnd: " + e); }
        return DefWindowProc(h, msg, w, l);
    }

    static void Shutdown()
    {
        foreach (IntPtr hk in hooks) UnhookWinEvent(hk);
        foreach (IntPtr t in new List<IntPtr>(prontas.Keys)) Revelar(t);
        foreach (IntPtr t in new List<IntPtr>(semBotoes.Keys)) DevolveBotoes(t);
        if (mesaW != IntPtr.Zero) DestroyWindow(mesaW);
        foreach (Ov o in ovs.Values) DestroyWindow(o.H);
        ovs.Clear();
        KillTimer(mainW, (IntPtr)1);
        KillTimer(mainW, (IntPtr)2);
        DestroyWindow(mainW);
        PostQuitMessage(0);
    }

    // ---- Varredura e deteccao ----

    static List<Tgt> Scan()
    {
        List<Tgt> list = new List<Tgt>();
        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            try { Tgt t = Describe(h); if (t != null) list.Add(t); }
            catch (Exception e) { Log("scan: " + e); }
            return true;
        }, IntPtr.Zero);
        return list;
    }

    static Tgt Describe(IntPtr h)
    {
        if (!IsWindowVisible(h) || IsIconic(h)) return null;
        string cls = ClassOf(h);
        if (cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd" || cls == "Progman" || cls == "WorkerW" || cls == "BolinhasOverlay") return null;
        int cloaked;
        DwmGetInt(h, 14, out cloaked, 4);
        if (cloaked != 0) return null;
        if ((GetWindowLong(h, GWL_EXSTYLE) & WS_EX_TOOLWINDOW) != 0) return null;
        uint pid;
        GetWindowThreadProcessId(h, out pid);
        if (pid == myPid) return null;
        Proc pi;
        if (!procCache.TryGetValue(h, out pi) || pi.Pid != pid)
        {
            pi = new Proc(); pi.Pid = pid; pi.Ok = ProcInfo(pid, out pi.Exe, out pi.Elev);
            procCache[h] = pi;
        }
        string exe = pi.Exe; bool elev = pi.Elev, ok = pi.Ok;
        if (ok && exe.Equals("seelen-ui.exe", StringComparison.OrdinalIgnoreCase)) return null;
        RECT wr;
        GetWindowRect(h, out wr);
        Rectangle wrc = Rectangle.FromLTRB(wr.L, wr.T, wr.R, wr.B);
        if (wrc.Width <= 0 || wrc.Height <= 0) return null;
        int style = GetWindowLong(h, GWL_STYLE);
        bool hasCap = (style & WS_CAPTION) == WS_CAPTION || (style & WS_SYSMENU) != 0;
        if (TelaCheia(h)) return null;

        Tgt t = new Tgt();
        t.H = h; t.Pid = pid; t.Cls = cls; t.Win = wr; t.Max = IsZoomed(h);
        t.Dpi = DpiMon(h); // do monitor: vale tambem para programas sem suporte a DPI
        if (ok) t.Exe = exe;
        SemBotoes sb;
        if (semBotoes.TryGetValue(h, out sb))
        {
            if (!Vidro(h)) DevolveBotoes(h); // o Visual Mac fechou ou devolveu a opacidade
            else
            {
                if ((style & WS_SYSMENU) != 0) EscondeBotoes(h); // o programa refez a propria barra
                float k = t.Dpi / (float)sb.Dpi;
                t.Area = AreaVidro(h, wrc, t.Max, (int)(sb.W * k), wrc.Top + (int)(sb.Base * k) - Visivel(h, wrc, t.Max).Top);
                t.Has = sb.Has; t.Metodo = t.Area.Width < 40 || t.Area.Height < 12 ? "nenhum" : "VIDRO";
                return t;
            }
        }
        if (!ok || elev) { t.Skip = ok ? "elevado" : "processo inacessivel"; return t; }

        Rectangle area;
        ocupado = false;
        if (TryTbi(h, wrc, t.Btn, out area)) t.Metodo = "TITLEBARINFOEX";
        else if (TryHit(h, wrc, t.Btn, t.Dpi, out area)) t.Metodo = "NCHITTEST";
        else if (TryDwm(h, wrc, t.Btn, t.Dpi, cls == "CabinetWClass", out area)) t.Metodo = "DWM";
        if (ocupado) { t.Ocupada = true; t.Metodo = "nenhum"; return t; } // nao respondeu a tempo: nao confiar em leitura parcial
        if (t.Metodo == "nenhum") return hasCap ? t : null;
        // TITLEBARINFOEX informa botoes menores que os desenhados; o DWM da a faixa inteira
        RECT cr;
        if (t.Metodo != "DWM" && DwmGetRect(h, 5, out cr, 16) == 0 && cr.R - cr.L >= 30 && cr.R - cr.L <= 260 * t.Dpi / 96f && cr.B > cr.T)
        {
            Rectangle cb = Rectangle.FromLTRB(cr.L + wrc.Left, cr.T + wrc.Top, cr.R + wrc.Left, cr.B + wrc.Top);
            if (cb.IntersectsWith(area)) area = Rectangle.Union(area, cb);
        }
        // quais botoes existem vem do estilo; a area cobre todos eles e ao menos os 3 slots (66 px)
        t.Has = new bool[] { true, (style & 0x20000) != 0 || !t.Btn[0].IsEmpty, (style & 0x10000) != 0 || !t.Btn[1].IsEmpty };
        int need = (int)Math.Ceiling(66 * t.Dpi / 96f), n = 1 + (t.Has[1] ? 1 : 0) + (t.Has[2] ? 1 : 0);
        if (t.Btn[2].Width <= 60 * t.Dpi / 96f) need = Math.Max(need, n * t.Btn[2].Width);
        if (area.Width < need) area = Rectangle.FromLTRB(area.Right - need, area.Top, area.Right, area.Bottom);
        RECT er;
        if (DwmGetRect(h, 9, out er, 16) == 0) area.Intersect(Rectangle.FromLTRB(er.L, er.T, er.R, er.B)); // borda invisivel
        MONITORINFO mi = new MONITORINFO();
        mi.cb = Marshal.SizeOf(typeof(MONITORINFO));
        if (t.Max && GetMonitorInfo(MonitorFromWindow(h, 2), ref mi)) area.Intersect(Rectangle.FromLTRB(mi.rcW.L, mi.rcW.T, mi.rcW.R, mi.rcW.B));
        if (area.Width < 40 || area.Height < 12) { t.Metodo = "nenhum"; return hasCap ? t : null; }
        t.Area = area;
        return t;
    }

    // ---- Janelas translucidas ----
    // O Visual Mac deixa algumas janelas translucidas. Nelas um remendo opaco aparece como um retangulo,
    // entao os botoes nativos sao escondidos (sem WS_SYSMENU) e a overlay desenha so as bolinhas.

    sealed class SemBotoes { public int W, Base; public uint Dpi; public bool[] Has; }
    static readonly Dictionary<IntPtr, SemBotoes> semBotoes = new Dictionary<IntPtr, SemBotoes>();
    static readonly HashSet<IntPtr> semVidro = new HashSet<IntPtr>(); // nao aceitaram perder os botoes: seguem com o remendo
    const string MarcaBotoes = "Bolinhas.SemBotoes"; // fica na janela: se este processo cair, a proxima partida devolve

    static bool Vidro(IntPtr h) { return GetProp(h, "VisualMacOpacidade") != IntPtr.Zero; } // marca posta pelo Mac.exe

    static bool EscondeBotoes(IntPtr h)
    {
        if (IsHungAppWindow(h) || !SetProp(h, MarcaBotoes, (IntPtr)1)) return false;
        SetWindowLong(h, GWL_STYLE, GetWindowLong(h, GWL_STYLE) & ~WS_SYSMENU);
        if ((GetWindowLong(h, GWL_STYLE) & WS_SYSMENU) != 0) { RemoveProp(h, MarcaBotoes); return false; }
        SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, 0x4037 /*ASYNC|FRAMECHANGED|NOACTIVATE|NOZORDER|NOMOVE|NOSIZE*/);
        return true;
    }

    static void DevolveBotoes(IntPtr h)
    {
        semBotoes.Remove(h); bgCache.Remove(h);
        if (!IsWindow(h)) return;
        SetWindowLong(h, GWL_STYLE, GetWindowLong(h, GWL_STYLE) | WS_SYSMENU);
        SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, 0x4037);
        RemoveProp(h, MarcaBotoes);
    }

    // Sem os botoes o Windows nao informa mais a faixa: vale a medida de antes, presa ao canto superior direito visivel.
    static Rectangle Visivel(IntPtr h, Rectangle wrc, bool max)
    {
        RECT er;
        Rectangle v = DwmGetRect(h, 9, out er, 16) == 0 ? Rectangle.FromLTRB(er.L, er.T, er.R, er.B) : wrc;
        MONITORINFO mi = new MONITORINFO();
        mi.cb = Marshal.SizeOf(typeof(MONITORINFO));
        if (max && GetMonitorInfo(MonitorFromWindow(h, 2), ref mi)) v.Intersect(Rectangle.FromLTRB(mi.rcW.L, mi.rcW.T, mi.rcW.R, mi.rcW.B));
        return v;
    }

    static Rectangle AreaVidro(IntPtr h, Rectangle wrc, bool max, int larg, int alt)
    {
        Rectangle v = Visivel(h, wrc, max);
        return Rectangle.Intersect(v, new Rectangle(v.Right - larg, v.Top, larg, alt));
    }

    static bool ocupado; // a ultima janela descrita estourou o tempo de resposta
    static int retentar;
    sealed class Proc { public uint Pid; public string Exe; public bool Elev, Ok; }
    static readonly Dictionary<IntPtr, Proc> procCache = new Dictionary<IntPtr, Proc>();
    sealed class NcCache { public int W, Dpi, Tick; public bool Max; public Rectangle[] Rel = new Rectangle[3]; }
    static readonly Dictionary<IntPtr, NcCache> ncCache = new Dictionary<IntPtr, NcCache>();

    // Le botoes por WM_NCHITTEST (so leitura). Btn: [0]=min, [1]=max, [2]=fechar. Cache relativo ao canto sup. dir.
    static bool TryHit(IntPtr h, Rectangle wrc, Rectangle[] btn, uint dpi, out Rectangle area)
    {
        area = Rectangle.Empty;
        float s = dpi / 96f;
        bool isMax = IsZoomed(h);
        NcCache c;
        bool tem = ncCache.TryGetValue(h, out c) && c.Max == isMax && c.Dpi == (int)dpi;
        if (tem && c.Rel[2].IsEmpty) tem = c.W == wrc.Width && Environment.TickCount - c.Tick < 10000;
        else if (tem) // os botoes seguem o canto direito; confirma so o centro do fechar
        {
            int cod;
            if (!HitCode(h, wrc.Right + c.Rel[2].Left + c.Rel[2].Width / 2, wrc.Top + c.Rel[2].Top + c.Rel[2].Height / 2, out cod)) return false;
            tem = cod == 20;
        }
        if (!tem)
        {
            c = new NcCache { W = wrc.Width, Max = isMax, Dpi = (int)dpi, Tick = Environment.TickCount };
            int y = wrc.Top + (int)(16 * s);
            int[] minX = { int.MaxValue, int.MaxValue, int.MaxValue };
            int[] maxX = { int.MinValue, int.MinValue, int.MinValue };
            int[] codes = { 8, 9, 20 };
            for (int x = wrc.Right - 1; x >= Math.Max(wrc.Left, wrc.Right - (int)(320 * s)); x -= 6)
            {
                int code;
                if (!HitCode(h, x, y, out code)) return false;
                for (int k = 0; k < 3; k++)
                    if (code == codes[k]) { minX[k] = Math.Min(minX[k], x); maxX[k] = Math.Max(maxX[k], x); }
            }
            // altura: varredura vertical no botao fechar
            int top = int.MaxValue, bot = int.MinValue;
            if (maxX[2] != int.MinValue)
            {
                int cx = (minX[2] + maxX[2]) / 2;
                for (int yy = wrc.Top; yy < wrc.Top + (int)(48 * s); yy += 2)
                {
                    int code;
                    if (!HitCode(h, cx, yy, out code)) return false;
                    if (code == 20) { top = Math.Min(top, yy); bot = Math.Max(bot, yy + 2); }
                }
            }
            for (int k = 0; k < 3; k++)
            {
                if (maxX[k] == int.MinValue || top == int.MaxValue) { c.Rel[k] = Rectangle.Empty; continue; }
                c.Rel[k] = Rectangle.FromLTRB(minX[k] - wrc.Right, top - wrc.Top, maxX[k] + 6 - wrc.Right, bot - wrc.Top);
            }
            ncCache[h] = c;
        }
        for (int k = 0; k < 3; k++)
        {
            Rectangle r = c.Rel[k];
            btn[k] = r.IsEmpty ? Rectangle.Empty : Rectangle.FromLTRB(r.Left + wrc.Right, r.Top + wrc.Top, r.Right + wrc.Right, r.Bottom + wrc.Top);
            if (!btn[k].IsEmpty) area = area.IsEmpty ? btn[k] : Rectangle.Union(area, btn[k]);
        }
        return !btn[2].IsEmpty && area.Height >= 16; // precisa ao menos do fechar
    }

    static bool HitCode(IntPtr h, int x, int y, out int code)
    {
        IntPtr res;
        code = 0;
        IntPtr l = new IntPtr((y << 16) | (x & 0xFFFF));
        if (SendMessageTimeout(h, 0x84 /*WM_NCHITTEST*/, IntPtr.Zero, l, 3 /*BLOCK|ABORTIFHUNG*/, 50, out res) == IntPtr.Zero) { ocupado = true; return false; }
        code = (int)res.ToInt64();
        return true;
    }

    static bool TryTbi(IntPtr h, Rectangle wrc, Rectangle[] btn, out Rectangle area)
    {
        area = Rectangle.Empty;
        TBI t = new TBI();
        t.cb = Marshal.SizeOf(typeof(TBI));
        IntPtr p = Marshal.AllocHGlobal(t.cb);
        IntPtr res;
        try
        {
            Marshal.StructureToPtr(t, p, false);
            if (SendMessageTimeout(h, WM_GETTITLEBARINFOEX, IntPtr.Zero, p, 3 /*BLOCK|ABORTIFHUNG*/, 50, out res) == IntPtr.Zero) { ocupado = true; return false; }
            t = (TBI)Marshal.PtrToStructure(p, typeof(TBI));
        }
        finally { Marshal.FreeHGlobal(p); }
        int[] st = { t.s0, t.s1, t.s2, t.s3, t.s4, t.s5 };
        RECT[] rc = { t.r0, t.r1, t.r2, t.r3, t.r4, t.r5 };
        int[] idx = { 2, 3, 5 }; // min, max, fechar
        for (int k = 0; k < 3; k++)
        {
            if ((st[idx[k]] & STATE_INVISIBLE) != 0) return false;
            RECT r = rc[idx[k]];
            Rectangle b = Rectangle.FromLTRB(r.L, r.T, r.R, r.B);
            if (b.Width <= 0 || b.Height <= 0 || !Inside(b, wrc)) return false;
            // so vale se um clique ali for mesmo desse botao (barras desenhadas pelo programa mentem aqui)
            int cod;
            if (!HitCode(h, b.Left + b.Width / 2, b.Top + b.Height / 2, out cod) || cod != (k == 0 ? 8 : k == 1 ? 9 : 20)) return false;
            btn[k] = b;
        }
        area = Rectangle.Union(Rectangle.Union(btn[0], btn[1]), btn[2]);
        return area.Width >= 60 && area.Height >= 16;
    }

    static bool TryDwm(IntPtr h, Rectangle wrc, Rectangle[] btn, uint dpi, bool explorador, out Rectangle area)
    {
        area = Rectangle.Empty;
        RECT r;
        if (DwmGetRect(h, 5, out r, Marshal.SizeOf(typeof(RECT))) != 0) return false;
        Rectangle c = Rectangle.FromLTRB(r.L, r.T, r.R, r.B);
        c.Offset(wrc.Location);
        float s = dpi / 96f;
        if (c.Width < 60 || c.Width > 260 * s || c.Height < 16 || !Inside(c, wrc)) return false;
        // o Word desenha uma barra mais alta que a informada: usa a altura real da faixa de titulo
        int cx = c.Right - c.Width / 6, y = c.Top + c.Height / 2, cod;
        // o Explorador novo responde 1 (conteudo) na propria barra de titulo: nele vale a faixa do DWM
        if (!HitCode(h, cx, y, out cod) || (cod != 2 && cod != 8 && cod != 9 && cod != 20 && !(explorador && cod == 1))) return false; // titulo escondido
        while (y < wrc.Top + 64 * s && HitCode(h, cx, y, out cod) && (cod == 2 || cod == 8 || cod == 9 || cod == 20)) y += 2;
        if (y > c.Bottom) c.Height = y - c.Top;
        int w3 = c.Width / 3;
        btn[0] = new Rectangle(c.Left, c.Top, w3, c.Height);
        btn[1] = new Rectangle(c.Left + w3, c.Top, w3, c.Height);
        btn[2] = new Rectangle(c.Left + 2 * w3, c.Top, c.Width - 2 * w3, c.Height);
        area = c;
        return true;
    }

    static bool Inside(Rectangle b, Rectangle w)
    {
        return b.Left >= w.Left && b.Top >= w.Top && b.Right <= w.Right && b.Bottom <= w.Bottom;
    }

    static bool TelaCheia(IntPtr h)
    {
        RECT e;
        MONITORINFO mi = new MONITORINFO();
        mi.cb = Marshal.SizeOf(typeof(MONITORINFO));
        if (DwmGetRect(h, 9, out e, 16) != 0 || !GetMonitorInfo(MonitorFromWindow(h, 2), ref mi)) return false;
        return Cheia(e, mi.rcM, mi.rcW, IsZoomed(h) && (GetWindowLong(h, GWL_STYLE) & WS_CAPTION) == WS_CAPTION);
    }

    // Cobrir o monitor inteiro onde ha barra reservada e tela cheia; sem barra, a maximizada comum tambem cobre.
    static bool Cheia(RECT e, RECT m, RECT w, bool maxComBarra)
    {
        if (e.L > m.L || e.T > m.T || e.R < m.R || e.B < m.B) return false;
        return w.L != m.L || w.T != m.T || w.R != m.R || w.B != m.B || !maxComBarra;
    }

    static uint DpiMon(IntPtr h)
    {
        uint x, y;
        return GetDpiForMonitor(MonitorFromWindow(h, 2), 0, out x, out y) == 0 && x != 0 ? x : 96;
    }

    static bool ProcInfo(uint pid, out string name, out bool elev)
    {
        name = ""; elev = true;
        IntPtr hp = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
        if (hp == IntPtr.Zero) return false;
        try
        {
            StringBuilder sb = new StringBuilder(1024);
            int n = sb.Capacity;
            if (QueryFullProcessImageName(hp, 0, sb, ref n)) name = Path.GetFileName(sb.ToString());
            IntPtr tok;
            if (OpenProcessToken(hp, 8 /*TOKEN_QUERY*/, out tok))
            {
                int e, ret;
                if (GetTokenInformation(tok, 20 /*TokenElevation*/, out e, 4, out ret)) elev = e != 0;
                CloseHandle(tok);
            }
        }
        finally { CloseHandle(hp); }
        return true;
    }

    static string ClassOf(IntPtr h)
    {
        StringBuilder sb = new StringBuilder(256);
        GetClassName(h, sb, 256);
        return sb.ToString();
    }

    // ---- Overlays ----

    static string Chave(Ov o)
    {
        return o.Area + "|" + o.Focus + "|" + o.Bg.ToArgb() + "|" + o.S + "|" + o.Max + "|" + o.Has[0] + o.Has[1] + o.Has[2] + o.Loja;
    }

    static void Refresh()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg != prevFg) { prevFg = fg; SetTimer(mainW, (IntPtr)3, 250, IntPtr.Zero); } // rele a cor depois que a barra repinta
        HashSet<IntPtr> keep = new HashSet<IntPtr>();
        bool falta = false;
        foreach (Tgt t in Scan())
        {
            if (t.Skip != null || (soPid != 0 && t.Pid != soPid)) continue;
            Ov o;
            ovs.TryGetValue(t.H, out o);
            if (t.Ocupada) falta = true;
            if (t.Metodo == "nenhum") { if (o != null) keep.Add(t.H); continue; } // ocupado agora: mantem como estava
            keep.Add(t.H);
            if (voltando.Contains(t.H)) { if (o != null && o.Shown) Hide(o); continue; } // o genio esta trazendo a janela
            if (o == null)
            {
                o = new Ov();
                o.T = t.H;
                o.H = CreateWindowEx((uint)(WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW), "BolinhasOverlay", "", WS_POPUP, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero);
                int escuro; // ate conseguir ler a barra na tela: o tema da propria janela
                o.Bg = DwmGetInt(t.H, 20, out escuro, 4) == 0 && escuro != 0 ? Color.FromArgb(32, 32, 32) : Color.FromArgb(243, 243, 243);
                ovs[t.H] = o;
                SetTimer(mainW, (IntPtr)3, 250, IntPtr.Zero); // a janela nova pode ainda nao ter pintado a barra
                SetTimer(mainW, (IntPtr)7, 900, IntPtr.Zero); // nem ter recebido a transparencia do Visual Mac
            }
            o.Area = t.Area; o.Win = t.Win; o.Max = t.Max;
            o.S = t.Dpi / 96f;
            Color bg;
            o.Loja = t.Cls == "ApplicationFrameWindow" && t.Has[1] && t.Has[2] && Vidro(t.H);
            if (o.Loja) // ele desenha os proprios botoes e nao da para esconder: 3 de 46x32, presos ao canto
                o.Area = AreaVidro(t.H, Rectangle.FromLTRB(t.Win.L, t.Win.T, t.Win.R, t.Win.B), t.Max, (int)(138 * o.S), (int)(32 * o.S));
            else if (t.Metodo != "VIDRO" && Vidro(t.H) && !prontas.ContainsKey(t.H) && !semVidro.Contains(t.H))
            {
                if (EscondeBotoes(t.H)) { semBotoes[t.H] = new SemBotoes { W = t.Area.Width, Base = t.Area.Bottom - t.Win.T, Dpi = t.Dpi, Has = t.Has }; t.Metodo = "VIDRO"; }
                else if (!IsHungAppWindow(t.H)) semVidro.Add(t.H);
            }
            if (t.Metodo == "VIDRO" || o.Loja) o.Bg = Color.FromArgb(1, 0, 0, 0); // invisivel, mas ainda recebe o mouse
            else if (bgCache.TryGetValue(t.H, out bg)) o.Bg = bg;
            else if (ReadBg(o, out bg)) { o.Bg = bg; bgCache[t.H] = bg; }
            o.Focus = t.H == fg;
            o.Has = t.Has;
            string key = Chave(o);
            if (key != o.Key) { o.Key = key; Draw(o); }
            Place(o);
            if (!o.Shown) { ShowWindow(o.H, 8 /*SW_SHOWNA: nao mexe na ordem Z*/); o.Shown = true; }
        }
        foreach (IntPtr k in new List<IntPtr>(ovs.Keys)) if (!keep.Contains(k)) Drop(k);
        if (!falta) retentar = 0;
        else if (retentar++ < 5) SetTimer(mainW, (IntPtr)4, 250, IntPtr.Zero); // depois disso, a varredura de 3 s
    }

    // Cor da barra logo a esquerda dos botoes; false se ali estiver aparecendo outra janela.
    static bool ReadBg(Ov o, out Color cor)
    {
        cor = o.Bg;
        POINT p = new POINT();
        p.X = o.Area.Left - 4; p.Y = o.Area.Top + (int)(6 * o.S);
        if (GetAncestor(WindowFromPoint(p), 2) != o.T) return false;
        IntPtr dc = GetDC(IntPtr.Zero);
        uint c = GetPixel(dc, p.X, p.Y);
        ReleaseDC(IntPtr.Zero, dc);
        if (c == 0xFFFFFFFF) return false;
        cor = Color.FromArgb(255, (int)(c & 0xFF), (int)((c >> 8) & 0xFF), (int)((c >> 16) & 0xFF));
        return true;
    }

    static void Draw(Ov o)
    {
        int w = o.Area.Width, h = o.Area.Height;
        if (w <= 0 || h <= 0) return;
        IntPtr scr = GetDC(IntPtr.Zero);
        IntPtr mem = CreateCompatibleDC(scr);
        BITMAPINFO bi = new BITMAPINFO();
        bi.bmiHeader.biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER));
        bi.bmiHeader.biWidth = w;
        bi.bmiHeader.biHeight = -h; // top-down
        bi.bmiHeader.biPlanes = 1;
        bi.bmiHeader.biBitCount = 32;
        IntPtr bits;
        IntPtr hb = CreateDIBSection(scr, ref bi, 0, out bits, IntPtr.Zero, 0);
        IntPtr old = SelectObject(mem, hb);
        try
        {
            using (Bitmap bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                Paint(g, o, w, h);
            }
            POINT dst = new POINT(); dst.X = o.Area.Left; dst.Y = o.Area.Top;
            SIZE sz = new SIZE(); sz.W = w; sz.H = h;
            POINT src = new POINT();
            BLENDFUNCTION bf = new BLENDFUNCTION();
            bf.BlendOp = 0; bf.SourceConstantAlpha = 255; bf.AlphaFormat = 1; // AC_SRC_ALPHA
            UpdateLayeredWindow(o.H, scr, ref dst, ref sz, mem, ref src, 0, ref bf, 2 /*ULW_ALPHA*/);
        }
        finally
        {
            SelectObject(mem, old);
            DeleteObject(hb);
            DeleteDC(mem);
            ReleaseDC(IntPtr.Zero, scr);
        }
    }

    static void Geo(Ov o, int i, out float cx, out float cy, out float d)
    {
        float s = o.S;
        d = 12 * s;
        float gap = 8 * s;
        float x0 = o.Area.Width - 14 * s - (3 * d + 2 * gap);
        float y0 = (o.Area.Height - d) / 2f;
        cx = x0 + i * (d + gap) + d / 2;
        cy = y0 + d / 2;
        if (o.Loja) { d = 15 * s; cx = o.Area.Width - (115 - 46 * i) * s; if (o.Max) cy -= 1.2f * s; } // 15: cobre o desenho do botao nativo
    }

    static void Paint(Graphics g, Ov o, int w, int h)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);
        using (SolidBrush bb = new SolidBrush(o.Bg)) g.FillRectangle(bb, 0, 0, w, h);
        if (!o.Max) // respeita o canto arredondado da janela
        {
            float rr = 8 * o.S;
            using (GraphicsPath gp = new GraphicsPath())
            using (SolidBrush cb = new SolidBrush(Color.Transparent))
            {
                gp.AddArc(w - 2 * rr, 0, 2 * rr, 2 * rr, 270, 90);
                gp.AddLine(w, rr, w, 0);
                gp.CloseFigure();
                g.CompositingMode = CompositingMode.SourceCopy;
                g.FillPath(cb, gp);
                g.CompositingMode = CompositingMode.SourceOver;
            }
        }
        for (int i = 0; i < 3; i++)
        {
            if (!o.Has[i]) continue;
            float cx, cy, d;
            Geo(o, i, out cx, out cy, out d);
            Color fc = o.Focus ? Cols[i] : Gray;
            using (SolidBrush b = new SolidBrush(fc)) g.FillEllipse(b, cx - d / 2, cy - d / 2, d, d);
            Color ec = Color.FromArgb(255, (int)(fc.R * 0.8), (int)(fc.G * 0.8), (int)(fc.B * 0.8));
            using (Pen p = new Pen(ec, 1f)) g.DrawEllipse(p, cx - d / 2 + 0.5f, cy - d / 2 + 0.5f, d - 1, d - 1);
            if (o.Hover)
            {
                float a = 2.5f * o.S;
                using (Pen p = new Pen(Color.FromArgb(140, 0, 0, 0), Math.Max(1f, 1.2f * o.S)))
                {
                    if (i == 0) { g.DrawLine(p, cx - a, cy - a, cx + a, cy + a); g.DrawLine(p, cx - a, cy + a, cx + a, cy - a); }
                    else if (i == 1) g.DrawLine(p, cx - a, cy, cx + a, cy);
                    else { g.DrawLine(p, cx - a, cy, cx + a, cy); g.DrawLine(p, cx, cy - a, cx, cy + a); }
                }
            }
        }
    }

    static int Hit(Ov o, IntPtr l)
    {
        long v = l.ToInt64();
        float x = (short)(v & 0xFFFF), y = (short)((v >> 16) & 0xFFFF);
        int best = -1;
        double bd = 1e9;
        for (int i = 0; i < 3; i++)
        {
            if (!o.Has[i]) continue;
            float cx, cy, d;
            Geo(o, i, out cx, out cy, out d);
            double dist =Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
            if (dist <= d / 2 + 4 * o.S && dist < bd) { bd = dist; best = i; } // circulo + 4 px
        }
        return best;
    }

    static void Track(IntPtr h)
    {
        TME t = new TME();
        t.cb = Marshal.SizeOf(typeof(TME));
        t.flags = 2; // TME_LEAVE
        t.hwnd = h;
        TrackMouseEvent(ref t);
    }

    static void Act(Ov o, int k)
    {
        IntPtr t = o.T;
        if (k == 1) { Genio(o, false, delegate { ShowWindowAsync(t, 6 /*SW_MINIMIZE*/); PostMessage(mainW, WM_APP + 2, t, IntPtr.Zero); }); return; }
        if (k == 0) { Genio(o, true, delegate { Sys(t, SC_CLOSE); }); return; }
        Sys(t, IsZoomed(t) ? SC_RESTORE : SC_MAXIMIZE);
    }

    static void Sys(IntPtr t, uint cmd)
    {
        if (!PostMessage(t, WM_SYSCOMMAND, (IntPtr)cmd, IntPtr.Zero))
            Log("PostMessage falhou (erro " + Marshal.GetLastWin32Error() + ")");
    }

    // ---- ESC duas vezes: restaura a janela maximizada ----

    struct Esc { public bool Held, Has; public int T; public IntPtr Fg; }
    static Esc esc;
    static readonly byte[] raw = new byte[64];

    static void Tecla(IntPtr l)
    {
        uint cb = 64;
        int hdr = IntPtr.Size == 8 ? 24 : 16;
        uint n = GetRawInputData(l, 0x10000003 /*RID_INPUT*/, raw, ref cb, (uint)hdr);
        bool ehEsc = n != 0xFFFFFFFF && raw[0] == 1 && raw[hdr + 6] == 0x1B && raw[hdr + 7] == 0;
        bool solta = (raw[hdr + 2] & 1) != 0;
        Array.Clear(raw, 0, raw.Length); // nenhuma outra tecla e examinada nem guardada
        if (!ehEsc) return;
        IntPtr fg = GetForegroundWindow();
        bool vale = !solta && IsZoomed(fg) && !TelaCheia(fg);
        if (EscDuplo(ref esc, !solta, Environment.TickCount, fg, vale)) Sys(fg, SC_RESTORE);
    }

    // As duas pressoes precisam pegar a mesma janela ja maximizada (sair de tela cheia com ESC nao conta).
    static bool EscDuplo(ref Esc e, bool desce, int t, IntPtr fg, bool vale)
    {
        if (!desce) { e.Held = false; return false; }
        if (e.Held) return false; // repeticao de tecla segurada
        e.Held = true;
        if (vale && e.Has && e.Fg == fg && t - e.T <= 400) { e.Has = false; return true; }
        e.Has = vale; e.T = t; e.Fg = fg;
        return false;
    }

    // ---- Win+D: fecha a janela da frente ----

    // So janelas que tem bolinhas: exclui area de trabalho, barra, Seelen, menus e programas elevados.
    static IntPtr AlvoWinD(IntPtr frente, ICollection<IntPtr> comBolinhas)
    {
        return frente != IntPtr.Zero && comBolinhas.Contains(frente) ? frente : IntPtr.Zero;
    }

    static void WinD()
    {
        IntPtr t = AlvoWinD(GetForegroundWindow(), ovs.Keys);
        if (t != IntPtr.Zero && IsWindowVisible(t) && !IsIconic(t)) Act(ovs[t], 0);
    }

    // ---- Tecla Windows sozinha nao abre o Iniciar ----

    // Hook so de teclado, em thread propria. Ele olha apenas se a tecla e Windows ou "outra": nada e guardado nem registrado.
    // Ao soltar Windows sozinha, uma tecla neutra (0xE8) entra antes do keyup; o Iniciar nao abre e o keyup segue normal.
    static class TeclaWin
    {
        public struct Est { public bool Desce, Outra; public uint T; }

        // true = injetar a tecla neutra agora
        public static bool Passo(ref Est e, bool win, bool desce, uint t)
        {
            if (!win) { if (desce) e.Outra = true; return false; }
            if (desce)
            {
                // repeticao automatica nunca volta depois de outra tecla; entao isto e um novo aperto (o keyup se perdeu, ex.: Win+L)
                if (!e.Desce || e.Outra || t - e.T > 1500) e.Outra = false;
                e.Desce = true; e.T = t;
                return false;
            }
            bool so = e.Desce && !e.Outra;
            e.Desce = false; e.Outra = false;
            return so;
        }

        static readonly IntPtr Marca = (IntPtr)0x426F6C;
        static Est est;
        static IntPtr hook, entrada;
        static int cb;
        static HookProc proc;

        public static void Inicia()
        {
            Thread t = new Thread(Corpo, 256 * 1024);
            t.IsBackground = true;
            t.Priority = ThreadPriority.Highest;
            t.Start();
        }

        static void Corpo()
        {
            bool x64 = IntPtr.Size == 8;
            int u = x64 ? 8 : 4;
            cb = x64 ? 40 : 28;
            entrada = Marshal.AllocHGlobal(2 * cb); // dois INPUT prontos: o hook nao aloca nada
            for (int i = 0; i < 2 * cb; i++) Marshal.WriteByte(entrada, i, 0);
            for (int k = 0; k < 2; k++)
            {
                Marshal.WriteInt32(entrada, k * cb, 1); // INPUT_KEYBOARD
                Marshal.WriteInt16(entrada, k * cb + u, 0xE8);
                Marshal.WriteInt32(entrada, k * cb + u + 4, k * 2); // 2 = KEYUP
                Marshal.WriteIntPtr(entrada, k * cb + u + (x64 ? 16 : 12), Marca);
            }
            proc = Hook;
            hook = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) { Log("hook de teclado nao instalado"); return; }
            SetTimer(IntPtr.Zero, IntPtr.Zero, 60000, IntPtr.Zero); // o Windows descarta em silencio hooks que atrasam: renova
            MSG m;
            while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0)
                if (m.message == WM_TIMER && !est.Desce)
                {
                    UnhookWindowsHookEx(hook);
                    hook = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0);
                }
        }

        static IntPtr Hook(int n, IntPtr w, IntPtr l)
        {
            if (n == 0)
            {
                int f = Marshal.ReadInt32(l, 8);
                if ((f & 0x10) == 0) // ignora injetadas (inclui a nossa)
                {
                    int vk = Marshal.ReadInt32(l);
                    if (Passo(ref est, vk == 0x5B || vk == 0x5C, (f & 0x80) == 0, (uint)Marshal.ReadInt32(l, 12))) SendInput(2, entrada, cb);
                }
            }
            return CallNextHookEx(hook, n, w, l); // nunca engole nada
        }
    }

    // ---- Area de trabalho sem menu de contexto ----

    static IntPtr mesaW;

    // Janela sem superficie (nada a compor) logo acima do Progman, so enquanto nao ha icones para clicar.
    static void Mesa()
    {
        if (menuDesktop || soPid != 0) return;
        IntPtr pai = IntPtr.Zero, dv = IntPtr.Zero, n;
        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            string c = ClassOf(h);
            if (c == "Progman" || c == "WorkerW") dv = FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (dv != IntPtr.Zero) pai = h;
            return dv == IntPtr.Zero;
        }, IntPtr.Zero);
        IntPtr lv = dv == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(dv, IntPtr.Zero, "SysListView32", null);
        bool vazia = lv != IntPtr.Zero && SendMessageTimeout(lv, 0x1004 /*LVM_GETITEMCOUNT*/, IntPtr.Zero, IntPtr.Zero, 3, 100, out n) != IntPtr.Zero && n == IntPtr.Zero;
        if (!vazia) { if (mesaW != IntPtr.Zero) ShowWindow(mesaW, 0); return; }
        int x = GetSystemMetrics(76), y = GetSystemMetrics(77), w = GetSystemMetrics(78), a = GetSystemMetrics(79);
        if (mesaW == IntPtr.Zero)
            mesaW = CreateWindowEx((uint)(WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | 0x200000 /*NOREDIRECTIONBITMAP*/), "BolinhasOverlay", "", WS_POPUP, x, y, w, a, IntPtr.Zero, IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero);
        RECT r;
        GetWindowRect(mesaW, out r);
        if (IsWindowVisible(mesaW) && GetWindow(mesaW, 2 /*GW_HWNDNEXT*/) == pai && r.L == x && r.T == y && r.R == x + w && r.B == y + a) return;
        SetWindowPos(mesaW, (IntPtr)1 /*HWND_BOTTOM*/, x, y, w, a, 0x250 /*NOACTIVATE|SHOWWINDOW|NOOWNERZORDER*/);
    }

    // ---- Efeito genio ----

    // Estado de uma janela alheia que o genio minimizou. Enquanto minimizada ela so ganha WS_EX_LAYERED opaco;
    // o alfa 0 existe apenas durante a volta. A marca (SetProp) fica na propria janela e permite desfazer na proxima partida.
    sealed class Estado { public bool Era; public uint Key, F; public byte Alfa; }
    static readonly ConcurrentDictionary<IntPtr, Estado> prontas = new ConcurrentDictionary<IntPtr, Estado>();
    static readonly HashSet<IntPtr> voltando = new HashSet<IntPtr>(); // so na thread principal
    const string Marca = "Bolinhas.Volta";
    static int genioOn;
    static readonly AutoResetEvent bolinhasProntas = new AutoResetEvent(false);

    static void Transicoes(IntPtr h, bool ligadas) { int v = ligadas ? 0 : 1; DwmSetWindowAttribute(h, 3 /*TRANSITIONS_FORCEDISABLED*/, ref v, 4); }

    static bool Prepara(IntPtr h)
    {
        Estado e = new Estado();
        int ex = GetWindowLong(h, GWL_EXSTYLE);
        e.Era = (ex & WS_EX_LAYERED) != 0;
        if (e.Era) { if (!GetLayeredWindowAttributes(h, out e.Key, out e.Alfa, out e.F)) return false; } // desenha o proprio alfa: nao mexer
        else
        {
            SetWindowLong(h, GWL_EXSTYLE, ex | WS_EX_LAYERED);
            if (!SetLayeredWindowAttributes(h, 0, 255, 2)) { SetWindowLong(h, GWL_EXSTYLE, ex); return false; }
        }
        SetProp(h, Marca, (IntPtr)(e.Era ? 2 : 1));
        prontas[h] = e;
        return true;
    }

    // Desfaz tudo; pode ser chamada varias vezes e de qualquer thread.
    static void Revelar(IntPtr h)
    {
        Estado e;
        if (!prontas.TryRemove(h, out e) || !IsWindow(h)) return;
        SetLayeredWindowAttributes(h, e.Key, e.Era && (e.F & 2) != 0 ? e.Alfa : (byte)255, e.Era && e.F != 0 ? e.F | 2 : 2);
        if (!e.Era && !IsHungAppWindow(h)) SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) & ~WS_EX_LAYERED);
        Transicoes(h, true);
        RemoveProp(h, Marca);
    }

    // Se o Bolinhas foi morto no meio de uma volta, a partida seguinte devolve a janela.
    static void RecuperaPerdidas()
    {
        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            int m = (int)GetProp(h, Marca);
            if (GetProp(h, MarcaBotoes) != IntPtr.Zero) DevolveBotoes(h);
            if (m != 0) { prontas[h] = new Estado { Era = m == 2, Alfa = 255, F = 2 }; Revelar(h); }
            return true;
        }, IntPtr.Zero);
    }

    // Evento de restaurar (chega antes de a janela aparecer): esconde e deixa o genio traze-la.
    static void Volta(IntPtr h)
    {
        int on;
        SystemParametersInfo(0x1042, 0, out on, 0);
        if ((on == 0 && !forcarAnim) || !Gpu.Ok) { Revelar(h); Agendar(); return; }
        Estado e = prontas[h];
        SetLayeredWindowAttributes(h, e.Key, 0, e.F | 2);
        voltando.Add(h);
        SetTimer(mainW, (IntPtr)5, 1000, IntPtr.Zero);
        Gpu.Envia(delegate
        {
            try { Gpu.Volta(h); }
            finally { Revelar(h); PostMessage(mainW, WM_APP + 3, h, IntPtr.Zero); }
        });
    }

    // A acao (minimizar/fechar) sempre acontece, uma vez so, com ou sem animacao.
    static void Genio(Ov o, bool fechar, Action acao)
    {
        IntPtr t = o.T;
        int on;
        SystemParametersInfo(0x1042 /*SPI_GETCLIENTAREAANIMATION*/, 0, out on, 0);
        if ((on == 0 && !forcarAnim) || !Gpu.Ok || IsHungAppWindow(t) || Interlocked.Exchange(ref genioOn, 1) == 1) { acao(); return; }
        int feito = 0;
        Action uma = delegate { if (Interlocked.Exchange(ref feito, 1) == 0) acao(); };
        Timer limite = new Timer(delegate { uma(); }, null, 400, Timeout.Infinite); // captura lenta nao segura o clique
        Ov c = new Ov { T = t, Area = o.Area, S = o.S, Bg = o.Bg, Loja = o.Loja, Focus = o.Focus, Max = o.Max, Has = o.Has };
        Gpu.Envia(delegate
        {
            try { Gpu.Ida(c, fechar, uma, delegate { return feito != 0; }); }
            finally { uma(); limite.Dispose(); Interlocked.Exchange(ref genioOn, 0); }
        });
    }

    sealed class Dib : IDisposable
    {
        public IntPtr Dc, Bits; public int W, H; IntPtr bmp, old;
        public Dib(int w, int h)
        {
            W = w; H = h;
            BITMAPINFO bi = new BITMAPINFO();
            bi.bmiHeader.biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER));
            bi.bmiHeader.biWidth = w; bi.bmiHeader.biHeight = -h;
            bi.bmiHeader.biPlanes = 1; bi.bmiHeader.biBitCount = 32;
            Dc = CreateCompatibleDC(IntPtr.Zero);
            bmp = CreateDIBSection(Dc, ref bi, 0, out Bits, IntPtr.Zero, 0);
            if (bmp == IntPtr.Zero) { DeleteDC(Dc); throw new OutOfMemoryException("DIB"); }
            old = SelectObject(Dc, bmp);
        }
        public void Dispose() { SelectObject(Dc, old); DeleteObject(bmp); DeleteDC(Dc); }
        public bool Preta()
        {
            for (int i = 1; i < 16; i++)
                for (int j = 1; j < 16; j++)
                    if ((Marshal.ReadInt32(Bits, (H * j / 16 * W + W * i / 16) * 4) & 0xFFFFFF) != 0) return false;
            return true;
        }
    }

    // Direct3D 11 + DirectComposition por tabela de metodos COM (so DLLs do Windows). Tudo numa thread propria.
    static class Gpu
    {
        public const int Linhas = 64, Colunas = 8, Dura = 420, Alvo = 48;
        // ms sem animacao para soltar swapchain e textura MSAA (memoria de video); Palco recria no proximo uso
        public const int Ocioso = 10000;
        public static volatile bool Ok;

        delegate int DGuid(IntPtr t, ref Guid g, out IntPtr r);
        delegate uint DRel(IntPtr t);
        delegate int DCr(IntPtr t, IntPtr a, IntPtr b, out IntPtr r);
        delegate int DCr1(IntPtr t, IntPtr a, out IntPtr r);
        delegate int DSh(IntPtr t, IntPtr cod, IntPtr n, IntPtr link, out IntPtr r);
        delegate int DSc(IntPtr t, IntPtr dev, IntPtr desc, IntPtr saida, out IntPtr r);
        delegate int DBuf(IntPtr t, uint i, ref Guid g, out IntPtr r);
        delegate void DSetN(IntPtr t, uint slot, uint n, ref IntPtr a);
        delegate void DSetSh(IntPtr t, IntPtr sh, IntPtr inst, uint n);
        delegate void DDraw(IntPtr t, uint n, uint ini);
        delegate void DPtr(IntPtr t, IntPtr a);
        delegate void DUint(IntPtr t, uint a);
        delegate void DRt(IntPtr t, uint n, ref IntPtr rtv, IntPtr dsv);
        delegate void DVp(IntPtr t, uint n, float[] v);
        delegate void DUpd(IntPtr t, IntPtr res, uint sub, IntPtr caixa, IntPtr dados, uint linha, uint prof);
        delegate void DClr(IntPtr t, IntPtr rtv, float[] cor);
        delegate void DRes(IntPtr t, IntPtr dst, uint ds, IntPtr src, uint ss, int fmt);
        delegate int DPres(IntPtr t, uint sinc, uint f);
        delegate int DInt(IntPtr t, int v);
        delegate IntPtr DHnd(IntPtr t);
        delegate int DAlvo(IntPtr t, IntPtr hwnd, int topo, out IntPtr r);
        delegate int DOut(IntPtr t, out IntPtr r);
        delegate int DP(IntPtr t, IntPtr a);
        delegate int D0(IntPtr t);
        delegate void DVoid(IntPtr t);

        [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr ad, int tipo, IntPtr sw, uint f, IntPtr niveis, uint n, uint sdk, out IntPtr dev, out int nivel, out IntPtr ctx);
        [DllImport("dcomp.dll")] static extern int DCompositionCreateDevice(IntPtr dxgi, ref Guid g, out IntPtr r);
        [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)] static extern int D3DCompile(byte[] src, IntPtr n, string nome, IntPtr def, IntPtr inc, string ent, string alvo, uint f1, uint f2, out IntPtr cod, out IntPtr err);

        const string Hlsl = @"
cbuffer C : register(b0) { float4 tela; float4 foto; float4 lin[65]; };
Texture2D tx : register(t0); SamplerState sm : register(s0);
struct O { float4 pos : SV_Position; float2 uv : TEXCOORD0; };
O vs(uint id : SV_VertexID)
{
    uint q = id / 6, c = id % 6, col = q % 8, row = q / 8;
    uint dx = (c == 1 || c == 2 || c == 4) ? 1 : 0, dy = (c == 2 || c == 4 || c == 5) ? 1 : 0;
    float u = (col + dx) / 8.0;
    float4 l = lin[row + dy];
    O o;
    o.pos = float4(lerp(l.y, l.z, u) / tela.x * 2 - 1, 1 - l.x / tela.y * 2, 0, 1);
    o.uv = float2(u, (row + dy) / 64.0);
    return o;
}
float4 ps(O i) : SV_Target
{
    float2 q = abs(i.uv * foto.xy - foto.xy / 2) - (foto.xy / 2 - foto.z);
    float d = length(max(q, 0)) + min(max(q.x, q.y), 0) - foto.z;
    float a = saturate(0.5 - d / max(fwidth(d), 0.0001)) * tela.w;
    return float4(tx.Sample(sm, i.uv).rgb, 1) * a;
}";

        sealed class Foto { public IntPtr Tex, Srv; public int W, H, Uso; public float Raio; }

        static IntPtr win, dev, ctx, dxgi, fab, dc, alvo, vis, sc, espera, bb, ms, rtv, cb, vsS, psS, samp, rast, cbMem;
        static int tw, th, usos;
        static readonly float[] cbuf = new float[8 + (Linhas + 1) * 4];
        static readonly Dictionary<IntPtr, Foto> fotos = new Dictionary<IntPtr, Foto>();
        static readonly ConcurrentQueue<Action> fila = new ConcurrentQueue<Action>();
        static readonly Dictionary<long, Delegate> metodos = new Dictionary<long, Delegate>();
        static WndProcDel proc;

        static T F<T>(IntPtr o, int slot) where T : class
        {
            IntPtr fn = Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), slot * IntPtr.Size);
            Delegate d;
            if (!metodos.TryGetValue(fn.ToInt64(), out d) || !(d is T)) metodos[fn.ToInt64()] = d = Marshal.GetDelegateForFunctionPointer(fn, typeof(T));
            return (T)(object)d;
        }
        static void V(int hr, string onde) { if (hr < 0) throw new InvalidOperationException(onde + " 0x" + hr.ToString("X8")); }
        static void Rel(ref IntPtr p) { if (p != IntPtr.Zero) { F<DRel>(p, 2)(p); p = IntPtr.Zero; } }
        static IntPtr Desc(params int[] v) { IntPtr p = Marshal.AllocHGlobal(v.Length * 4); Marshal.Copy(v, 0, p, v.Length); return p; }
        static int Fl(float f) { return BitConverter.ToInt32(BitConverter.GetBytes(f), 0); }
        static IntPtr Cria(int slot, string nome, params int[] d)
        {
            IntPtr p = Desc(d), r;
            try { V(F<DCr>(dev, slot)(dev, p, IntPtr.Zero, out r), nome); }
            finally { Marshal.FreeHGlobal(p); }
            return r;
        }
        static IntPtr Cria1(int slot, string nome, params int[] d)
        {
            IntPtr p = Desc(d), r;
            try { V(F<DCr1>(dev, slot)(dev, p, out r), nome); }
            finally { Marshal.FreeHGlobal(p); }
            return r;
        }

        public static void Inicia()
        {
            Thread t = new Thread(Corpo, 512 * 1024);
            t.IsBackground = true;
            t.Priority = ThreadPriority.AboveNormal;
            t.Start();
        }

        public static void Envia(Action a) { fila.Enqueue(a); PostMessage(win, WM_APP, IntPtr.Zero, IntPtr.Zero); }

        static void Corpo()
        {
            proc = delegate(IntPtr h, uint m, IntPtr w, IntPtr l) { return DefWindowProc(h, m, w, l); };
            WNDCLASS wc = new WNDCLASS();
            wc.lpfn = proc; wc.cls = "BolinhasGenio"; wc.hInst = GetModuleHandle(null);
            RegisterClass(ref wc);
            // topmost, transparente a cliques, sem foco, sem superficie GDI
            win = CreateWindowEx(0x8 | 0x20 | 0x80 | 0x80000 | 0x8000000 | 0x200000, "BolinhasGenio", "", WS_POPUP, 0, 0, 64, 64, IntPtr.Zero, IntPtr.Zero, wc.hInst, IntPtr.Zero);
            SetLayeredWindowAttributes(win, 0, 255, 2);
            try { Aquece(); Ok = true; }
            catch (Exception e) { Log("genio sem GPU: " + e.Message); Solta(); }
            MSG msg;
            SetTimer(win, (IntPtr)1, Ocioso, IntPtr.Zero);
            while (GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
            {
                Action a;
                bool rodou = false;
                while (fila.TryDequeue(out a))
                {
                    rodou = true;
                    try { a(); }
                    catch (Exception e)
                    {
                        Log("genio: " + e.Message);
                        ShowWindow(win, 0);
                        Solta(); // placa reiniciada: recria no proximo uso
                    }
                }
                if (rodou) SetTimer(win, (IntPtr)1, Ocioso, IntPtr.Zero); // animacao: recomeca a contagem
                else if (msg.hwnd == win && msg.message == WM_TIMER)
                {
                    KillTimer(win, (IntPtr)1);
                    try { SoltaTela(); }
                    catch (Exception e) { Log("genio: " + e.Message); Solta(); }
                }
                DispatchMessage(ref msg);
            }
        }

        static void Garante()
        {
            if (dev != IntPtr.Zero && F<D0>(dev, 39)(dev) == 0) return; // GetDeviceRemovedReason
            Solta();
            int nivel;
            V(D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20 /*BGRA*/, IntPtr.Zero, 0, 7, out dev, out nivel, out ctx), "D3D11CreateDevice");
            Guid gDxgi = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c"), gFab = new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0"), gDc = new Guid("C37EA93A-E7AA-450D-B16F-9746CB0407F3");
            V(F<DGuid>(dev, 0)(dev, ref gDxgi, out dxgi), "IDXGIDevice");
            F<DInt>(dxgi, 10)(dxgi, 5); // prioridade na GPU (o Windows pode recusar; tudo bem)
            IntPtr ad;
            V(F<DOut>(dxgi, 7)(dxgi, out ad), "GetAdapter");
            int hr = F<DGuid>(ad, 6)(ad, ref gFab, out fab);
            Rel(ref ad);
            V(hr, "IDXGIFactory2");
            V(DCompositionCreateDevice(dxgi, ref gDc, out dc), "DComposition");
            V(F<DAlvo>(dc, 6)(dc, win, 1, out alvo), "alvo");
            V(F<DOut>(dc, 7)(dc, out vis), "visual");
            V(F<DP>(alvo, 3)(alvo, vis), "raiz");

            vsS = Shader("vs", "vs_4_0", 12);
            psS = Shader("ps", "ps_4_0", 15);
            cb = Cria(3, "constantes", cbuf.Length * 4, 0, 4, 0, 0, 0);
            samp = Cria1(23, "amostrador", 0x55 /*anisotropico*/, 3, 3, 3, 0, 4, 1, 0, 0, 0, 0, 0, Fl(float.MaxValue));
            rast = Cria1(22, "rasterizador", 3, 1, 0, 0, 0, 0, 1, 0, 1, 0);
            cbMem = Marshal.AllocHGlobal(cbuf.Length * 4);

            F<DUint>(ctx, 24)(ctx, 4); // lista de triangulos
            F<DSetSh>(ctx, 11)(ctx, vsS, IntPtr.Zero, 0);
            F<DSetSh>(ctx, 9)(ctx, psS, IntPtr.Zero, 0);
            F<DSetN>(ctx, 7)(ctx, 0, 1, ref cb);
            F<DSetN>(ctx, 16)(ctx, 0, 1, ref cb);
            F<DSetN>(ctx, 10)(ctx, 0, 1, ref samp);
            F<DPtr>(ctx, 43)(ctx, rast);
        }

        static IntPtr Shader(string ent, string perfil, int slot)
        {
            byte[] src = Encoding.ASCII.GetBytes(Hlsl);
            IntPtr cod, err, r;
            V(D3DCompile(src, (IntPtr)src.Length, "genio", IntPtr.Zero, IntPtr.Zero, ent, perfil, 0, 0, out cod, out err), "D3DCompile " + ent);
            Rel(ref err);
            int hr = F<DSh>(dev, slot)(dev, F<DHnd>(cod, 3)(cod), F<DHnd>(cod, 4)(cod), IntPtr.Zero, out r);
            Rel(ref cod);
            V(hr, "shader " + ent);
            return r;
        }

        static void SoltaTela()
        {
            if (sc != IntPtr.Zero)
            {
                // sem isso o contexto e o visual seguram os buffers e a memoria nao volta
                if (ctx != IntPtr.Zero) { IntPtr nada = IntPtr.Zero; F<DRt>(ctx, 33)(ctx, 0, ref nada, IntPtr.Zero); }
                if (vis != IntPtr.Zero && dc != IntPtr.Zero) { F<DP>(vis, 15)(vis, IntPtr.Zero); F<D0>(dc, 3)(dc); }
            }
            Rel(ref bb); Rel(ref rtv); Rel(ref ms);
            if (espera != IntPtr.Zero) { CloseHandle(espera); espera = IntPtr.Zero; }
            Rel(ref sc);
            tw = th = 0;
            if (ctx != IntPtr.Zero) F<DVoid>(ctx, 111)(ctx); // Flush: a GPU termina o que ainda usava os buffers
        }

        static void Solta()
        {
            foreach (Foto f in fotos.Values) SoltaFoto(f);
            fotos.Clear();
            SoltaTela();
            Rel(ref cb); Rel(ref samp); Rel(ref rast); Rel(ref vsS); Rel(ref psS);
            Rel(ref vis); Rel(ref alvo); Rel(ref dc); Rel(ref fab); Rel(ref dxgi); Rel(ref ctx); Rel(ref dev);
            if (cbMem != IntPtr.Zero) { Marshal.FreeHGlobal(cbMem); cbMem = IntPtr.Zero; }
            metodos.Clear();
        }

        // Poe a janela do genio sobre o monitor (so ele) e garante os buffers do tamanho certo.
        static void Palco(RECT m)
        {
            int w = m.R - m.L, h = m.B - m.T;
            if (w != tw || h != th)
            {
                SoltaTela();
                IntPtr d = Desc(w, h, 87 /*BGRA8*/, 0, 1, 0, 0x20, 2, 0, 3 /*FLIP_SEQUENTIAL*/, 1 /*PREMULTIPLIED*/, 64 /*LATENCY_WAITABLE*/), sc1;
                int hr = F<DSc>(fab, 24)(fab, dev, d, IntPtr.Zero, out sc1);
                Marshal.FreeHGlobal(d);
                V(hr, "cadeia de quadros");
                Guid g2 = new Guid("a8be2ac4-199f-4946-b331-79599fb98de7"), gT = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
                hr = F<DGuid>(sc1, 0)(sc1, ref g2, out sc);
                Rel(ref sc1);
                V(hr, "IDXGISwapChain2");
                F<DInt>(sc, 31)(sc, 1);
                espera = F<DHnd>(sc, 33)(sc);
                V(F<DBuf>(sc, 9)(sc, 0, ref gT, out bb), "buffer");
                ms = Cria(5, "tela 4x", w, h, 1, 1, 87, 4, 0, 0, 0x20, 0, 0);
                V(F<DCr>(dev, 9)(dev, ms, IntPtr.Zero, out rtv), "vista da tela");
                V(F<DP>(vis, 15)(vis, sc), "conteudo");
                V(F<D0>(dc, 3)(dc), "commit");
                tw = w; th = h;
            }
            SetWindowPos(win, (IntPtr)(-1), m.L, m.T, w, h, 0x250 /*NOACTIVATE|SHOWWINDOW|NOOWNERZORDER*/);
        }

        static float E(float x) { x = Math.Max(0, Math.Min(1, x)); return x * x * x * (x * (x * 6 - 15) + 10); }

        // Linha i da malha: y, esquerda, direita. As laterais sao curvas em S entre o topo da janela e o dock; a base desce antes do topo.
        public static void Forma(float t, RectangleF jan, RectangleF doca, float[] l, int ini)
        {
            float k = E(t / 0.5f), yb = jan.Bottom + (doca.Bottom - jan.Bottom) * E(t / 0.75f), yt = jan.Top + (doca.Top - jan.Top) * E((t - 0.2f) / 0.8f);
            float vao = Math.Max(1, doca.Top - jan.Top);
            for (int i = 0; i <= Linhas; i++)
            {
                float y = yt + (yb - yt) * i / Linhas, s = Math.Max(0, Math.Min(1, (y - jan.Top) / vao));
                s = s * s * (3 - 2 * s) * k;
                l[ini + i * 4] = y;
                l[ini + i * 4 + 1] = jan.Left + (doca.Left - jan.Left) * s;
                l[ini + i * 4 + 2] = jan.Right + (doca.Right - jan.Right) * s;
            }
        }

        static void Quadro(Foto f, RectangleF jan, RectangleF doca, float t, float alfa)
        {
            WaitForSingleObject(espera, 100);
            cbuf[0] = tw; cbuf[1] = th; cbuf[3] = alfa;
            cbuf[4] = f.W; cbuf[5] = f.H; cbuf[6] = f.Raio;
            Forma(t, jan, doca, cbuf, 8);
            Marshal.Copy(cbuf, 0, cbMem, cbuf.Length);
            F<DUpd>(ctx, 48)(ctx, cb, 0, IntPtr.Zero, cbMem, 0, 0);
            F<DRt>(ctx, 33)(ctx, 1, ref rtv, IntPtr.Zero);
            F<DVp>(ctx, 44)(ctx, 1, new float[] { 0, 0, tw, th, 0, 1 });
            F<DClr>(ctx, 50)(ctx, rtv, new float[4]);
            if (alfa > 0)
            {
                F<DSetN>(ctx, 8)(ctx, 0, 1, ref f.Srv);
                F<DDraw>(ctx, 13)(ctx, Linhas * Colunas * 6, 0);
            }
            F<DRes>(ctx, 57)(ctx, bb, 0, ms, 0, 87);
            V(F<DPres>(sc, 8)(sc, 1, 0), "Present");
        }

        // O relogio decide a posicao; um quadro perdido nao atrasa a animacao.
        static void Toca(Foto f, RectangleF jan, RectangleF doca, bool ida, string nome)
        {
            List<double> marcas = new List<double>();
            DwmEnableMMCSS(true);
            try
            {
                Stopwatch s = Stopwatch.StartNew();
                float t;
                do
                {
                    t = Math.Min(1f, (float)(s.Elapsed.TotalMilliseconds / Dura));
                    float p = ida ? t : 1 - t;
                    Quadro(f, jan, doca, p, 1 - E((p - 0.9f) / 0.1f));
                    marcas.Add(s.Elapsed.TotalMilliseconds);
                } while (t < 1);
            }
            finally { DwmEnableMMCSS(false); }
            if (soPid == 0) return;
            List<double> v = new List<double>();
            for (int i = 1; i < marcas.Count; i++) v.Add(marcas[i] - marcas[i - 1]);
            v.Sort();
            Log(string.Format("teste: {0} {1} quadros em {2:F0} ms = {3:F0} qps; intervalo p50 {4:F1} p95 {5:F1} max {6:F1} ms", nome, marcas.Count, marcas[marcas.Count - 1],
                v.Count * 1000 / (marcas[marcas.Count - 1] - marcas[0]), v[v.Count / 2], v[(int)(v.Count * 0.95)], v[v.Count - 1]));
        }

        static void Fecha(Foto f) // ultimo quadro sempre vazio: nada pisca no proximo uso
        {
            Quadro(f, RectangleF.Empty, RectangleF.Empty, 0, 0);
            ShowWindow(win, 0);
        }

        static void Aquece()
        {
            Garante();
            MONITORINFO mi = new MONITORINFO();
            mi.cb = Marshal.SizeOf(typeof(MONITORINFO));
            GetMonitorInfo(MonitorFromWindow(win, 1), ref mi);
            Palco(mi.rcM);
            using (Dib d = new Dib(64, 64))
            {
                Foto f = Envia(d, 0, 0, 64, 64, 0);
                Quadro(f, new RectangleF(0, 0, 64, 64), new RectangleF(0, 0, 8, 8), 0.5f, 0.004f); // exercita shaders e JIT, invisivel
                Fecha(f);
                SoltaFoto(f);
            }
        }

        static Foto Envia(Dib d, int x, int y, int w, int h, float raio)
        {
            Foto f = new Foto { W = w, H = h, Raio = raio };
            f.Tex = Cria(5, "foto", w, h, 0, 1, 87, 1, 0, 0, 0x28 /*textura|alvo*/, 0, 1 /*gera mips*/);
            V(F<DCr>(dev, 7)(dev, f.Tex, IntPtr.Zero, out f.Srv), "vista da foto");
            F<DUpd>(ctx, 48)(ctx, f.Tex, 0, IntPtr.Zero, new IntPtr(d.Bits.ToInt64() + ((long)y * d.W + x) * 4), (uint)d.W * 4, 0);
            F<DPtr>(ctx, 54)(ctx, f.Srv);
            return f;
        }

        static void SoltaFoto(Foto f) { Rel(ref f.Srv); Rel(ref f.Tex); }

        public static void Esquece(IntPtr h)
        {
            Foto f;
            if (fotos.TryGetValue(h, out f)) { fotos.Remove(h); SoltaFoto(f); }
        }

        static bool Cena(IntPtr t, out RECT er, out MONITORINFO mi, out RectangleF jan, out RectangleF doca)
        {
            mi = new MONITORINFO();
            mi.cb = Marshal.SizeOf(typeof(MONITORINFO));
            jan = doca = RectangleF.Empty;
            if (DwmGetRect(t, 9, out er, 16) != 0 || er.R - er.L < 8 || er.B - er.T < 8 || !GetMonitorInfo(MonitorFromWindow(t, 2), ref mi)) return false;
            jan = new RectangleF(er.L - mi.rcM.L, er.T - mi.rcM.T, er.R - er.L, er.B - er.T);
            uint dx, dy;
            float lado = Alvo * (GetDpiForMonitor(MonitorFromWindow(t, 2), 0, out dx, out dy) == 0 ? dx / 96f : 1);
            int w = mi.rcM.R - mi.rcM.L, h = mi.rcM.B - mi.rcM.T;
            doca = new RectangleF((w - lado) / 2, h - lado - 8, lado, lado);
            return true;
        }

        public static void Ida(Ov o, bool fechar, Action uma, Func<bool> atrasou)
        {
            IntPtr t = o.T;
            RECT er, wr; MONITORINFO mi; RectangleF jan, doca;
            Stopwatch s = Stopwatch.StartNew();
            Garante();
            if (!GetWindowRect(t, out wr) || !Cena(t, out er, out mi, out jan, out doca)) return;
            Foto f;
            using (Dib d = new Dib(wr.R - wr.L, wr.B - wr.T))
            {
                PrintWindow(t, d.Dc, 2 /*PW_RENDERFULLCONTENT*/);
                if (d.Preta())
                {
                    IntPtr scr = GetDC(IntPtr.Zero);
                    StretchBlt(d.Dc, 0, 0, d.W, d.H, scr, wr.L, wr.T, d.W, d.H, 0xCC0020);
                    ReleaseDC(IntPtr.Zero, scr);
                }
                // a foto traz os botoes nativos; pinta as bolinhas por cima para nao trocarem no primeiro quadro
                using (Bitmap foto = new Bitmap(d.W, d.H, d.W * 4, PixelFormat.Format32bppRgb, d.Bits))
                using (Graphics g = Graphics.FromImage(foto))
                using (Bitmap b = new Bitmap(o.Area.Width, o.Area.Height, PixelFormat.Format32bppPArgb))
                {
                    using (Graphics gb = Graphics.FromImage(b)) Paint(gb, o, b.Width, b.Height);
                    g.DrawImage(b, new Rectangle(o.Area.Left - wr.L, o.Area.Top - wr.T, b.Width, b.Height));
                }
                if (atrasou()) return;
                f = Envia(d, er.L - wr.L, er.T - wr.T, er.R - er.L, er.B - er.T, o.Max ? 0 : 8 * o.S);
            }
            bool guarda = false;
            try
            {
                Transicoes(t, false);
                Palco(mi.rcM);
                Quadro(f, jan, doca, 0, 1);
                DwmFlush();
                if (soPid != 0) Log("teste: clique ate a acao " + s.ElapsedMilliseconds + " ms");
                uma();
                Toca(f, jan, doca, true, fechar ? "fechar" : "minimizar");
                Fecha(f);
                if (!fechar)
                {
                    for (int i = 0; i < 20 && !IsIconic(t); i++) Thread.Sleep(10);
                    guarda = IsIconic(t) && !IsHungAppWindow(t) && Prepara(t);
                }
            }
            finally
            {
                if (guarda)
                {
                    Esquece(t);
                    f.Uso = ++usos;
                    fotos[t] = f;
                    if (fotos.Count > 4) // guarda as 4 ultimas; as outras voltam sem animacao
                    {
                        IntPtr velha = t;
                        foreach (KeyValuePair<IntPtr, Foto> k in fotos) if (k.Value.Uso < fotos[velha].Uso) velha = k.Key;
                        Esquece(velha);
                        Revelar(velha);
                    }
                }
                else { SoltaFoto(f); if (IsWindow(t)) Transicoes(t, true); }
            }
        }

        public static void Volta(IntPtr t)
        {
            Garante();
            Foto f;
            if (!fotos.TryGetValue(t, out f)) return;
            for (int i = 0; i < 20 && IsIconic(t); i++) Thread.Sleep(5);
            RECT er; MONITORINFO mi; RectangleF jan, doca;
            if (IsIconic(t) || !Cena(t, out er, out mi, out jan, out doca)) { Esquece(t); return; }
            Palco(mi.rcM);
            Toca(f, jan, doca, false, "restaurar");
            Revelar(t);
            bolinhasProntas.Reset();
            PostMessage(mainW, WM_APP + 3, t, IntPtr.Zero);
            bolinhasProntas.WaitOne(300); // segura o ultimo quadro ate as bolinhas cobrirem os botoes nativos
            DwmFlush(); DwmFlush();
            Fecha(f);
            Esquece(t);
        }
    }

    // Autoteste (--teste): so logica, sem janelas. Codigo de saida = numero de falhas; detalhes no console.
    static int Teste()
    {
        int f = 0;
        Action<bool, string> v = delegate(bool ok, string nome) { if (!ok) f++; Console.WriteLine((ok ? "ok    " : "FALHA ") + nome); };
        try { AttachConsole(-1); } catch { }
        IntPtr a = (IntPtr)1, b = (IntPtr)2;
        Esc e = new Esc();
        v(!EscDuplo(ref e, true, 1000, a, true), "um ESC nao restaura");
        v(!EscDuplo(ref e, true, 1050, a, true), "tecla segurada nao conta");
        EscDuplo(ref e, false, 1100, a, false);
        v(EscDuplo(ref e, true, 1400, a, true), "dois ESC em 400 ms restauram");
        EscDuplo(ref e, false, 1410, a, false);
        v(!EscDuplo(ref e, true, 1500, a, true), "terceiro ESC comeca de novo");
        EscDuplo(ref e, false, 1510, a, false);
        v(!EscDuplo(ref e, true, 1901, a, true), "401 ms nao restaura");
        EscDuplo(ref e, false, 1910, a, false);
        v(!EscDuplo(ref e, true, 2000, b, true), "outra janela nao restaura");
        e = new Esc();
        EscDuplo(ref e, true, 3000, a, false); EscDuplo(ref e, false, 3010, a, false);
        v(!EscDuplo(ref e, true, 3200, a, true), "sair da tela cheia nao conta");
        RectangleF jan = new RectangleF(100, 50, 800, 600), doca = new RectangleF(936, 1032, 48, 48);
        bool ordem = true;
        float[] l = new float[(Gpu.Linhas + 1) * 4], ant = null;
        for (int q = 0; q <= 100; q++)
        {
            Gpu.Forma(q / 100f, jan, doca, l, 0);
            for (int i = 0; i <= Gpu.Linhas; i++)
            {
                if (l[i * 4 + 2] < l[i * 4 + 1] || (i > 0 && l[i * 4] < l[i * 4 - 4] - 0.01f)) ordem = false; // dobra
                if (ant != null && l[i * 4] < ant[i * 4] - 0.01f) ordem = false; // sobe
            }
            ant = (float[])l.Clone();
            if (q == 0) v(Math.Abs(l[0] - 50) < .1 && Math.Abs(l[1] - 100) < .1 && Math.Abs(l[Gpu.Linhas * 4] - 650) < .1 && Math.Abs(l[Gpu.Linhas * 4 + 2] - 900) < .1, "genio comeca igual a janela");
        }
        v(ordem, "genio nunca dobra nem sobe");
        v(Math.Abs(l[0] - doca.Top) < 1 && Math.Abs(l[2] - l[1] - 48) < 1, "genio termina no dock");
        // sequencias: W/w = Windows desce/sobe, K/k = outra tecla, . = 40 ms, _ = 2 s
        Func<string, int> neutras = delegate(string seq)
        {
            TeclaWin.Est e2 = new TeclaWin.Est();
            uint t2 = 1000;
            int nn = 0;
            foreach (char c in seq)
            {
                t2 += c == '_' ? 2000u : 40u;
                if (c == '.' || c == '_') continue;
                if (TeclaWin.Passo(ref e2, char.ToUpper(c) == 'W', char.IsUpper(c), t2)) nn++;
            }
            return nn;
        };
        v(neutras("Ww") == 1, "Win sozinha: neutraliza");
        v(neutras("WKkw") == 0 && neutras("WKwk") == 0, "Win+L e Win+E passam, em qualquer ordem de soltar");
        v(neutras("WwWw") == 2, "Win duas vezes: neutraliza as duas");
        v(neutras("WWWWWWw") == 1, "Win segurada com repeticao: neutraliza uma");
        v(neutras("WK_Ww") == 1 && neutras("W_Ww") == 1, "sessao bloqueada no meio (keyup perdido): a seguinte funciona");
        v(neutras("WK_WKkw") == 0, "depois do bloqueio, combinacao continua passando");
        v(neutras("KkwK") == 0, "keyup solto nao injeta");
        List<IntPtr> com = new List<IntPtr>(new IntPtr[] { a });
        v(AlvoWinD(a, com) == a, "Win+D fecha a janela da frente com bolinhas");
        v(AlvoWinD(b, com) == IntPtr.Zero, "Win+D ignora janela sem bolinhas (desktop, barra, Seelen, menu)");
        v(AlvoWinD(IntPtr.Zero, com) == IntPtr.Zero, "Win+D sem janela na frente nao faz nada");
        RECT m = new RECT { R = 1920, B = 1080 }, w = new RECT { T = 43, R = 1920, B = 1080 };
        v(Cheia(m, m, w, true), "F11 no monitor com barra e tela cheia");
        v(!Cheia(w, m, w, true), "maximizada no monitor com barra nao e");
        v(!Cheia(m, m, m, true) && Cheia(m, m, m, false), "monitor sem barra: decide pelo titulo");
        return f;
    }

    // ---- Utilitarios ----

    static int Listar()
    {
        StringBuilder sb = new StringBuilder();
        try { AttachConsole(-1); } catch { }
        foreach (Tgt t in Scan())
        {
            sb.AppendLine(string.Format("PID {0} {1} | classe {2} | metodo {3} | area {4} | btn {5} {6} {7} | skip {8}",
                t.Pid, t.Exe, t.Cls, t.Metodo, t.Area, t.Btn[0], t.Btn[1], t.Btn[2], t.Skip ?? "-"));
        }
        string txt = sb.ToString();
        try { File.WriteAllText(Path.Combine(Dir, "listar.txt"), txt, Encoding.UTF8); } catch (Exception e) { Log("listar: " + e); }
        try { Console.Write(txt); } catch { }
        return 0;
    }

    static void Log(string s)
    {
        try
        {
            string f = Path.Combine(Dir, "erro.log");
            if (File.Exists(f) && new FileInfo(f).Length > 200 * 1024) File.Delete(f);
            File.AppendAllText(f, DateTime.Now.ToString("s") + " " + s + Environment.NewLine);
        }
        catch { }
    }
}
