using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// Clique suave de teclado. Privacidade: nunca grava, registra ou envia teclas.
// Do evento usa so: pressionou?, repeticao?, categoria do som. bool[256] apenas para ignorar repeticao.
internal static class SomTeclas
{
    const int SR = 44100, SLOTS = 8, TAM_SLOT = 16384, TIMER_ID = 1, OCIOSO_MS = 3000;
    const int WM_INPUT = 0x00FF, WM_TIMER = 0x0113, WM_APP = 0x8000;
    const int MSG_SAIR = WM_APP + 1, MSG_CONFIG = WM_APP + 2;
    const uint RIDEV_INPUTSINK = 0x00000100, RID_INPUT = 0x10000003, RIM_TYPEKEYBOARD = 1;
    const uint WAVE_MAPPER = 0xFFFFFFFF, WHDR_DONE = 1;
    const double PICO_PADRAO = 0.22, PICO_ARQUIVO = 0.30;

    // variacao: tom +-4%, volume +-8%
    static readonly double[] TomV = { 0.96, 0.976, 0.99, 1.01, 1.024, 1.04 };
    static readonly double[] VolV = { 0.92, 0.96, 0.98, 1.02, 1.04, 1.08 };
    // sons: 0..7 teclas normais (tecla1..8), 8..9 graves (grande1..2)
    static readonly string[] NOMES = { "tecla1", "tecla2", "tecla3", "tecla4", "tecla5", "tecla6", "tecla7", "tecla8", "grande1", "grande2" };

    static readonly bool[] _pressionada = new bool[256];
    static readonly bool[] _prep = new bool[SLOTS];
    static readonly IntPtr[] _hdrs = new IntPtr[SLOTS];
    static readonly IntPtr[] _dados = new IntPtr[SLOTS];
    static readonly double[][][] _sons = new double[10][][];
    static readonly Random _rng = new Random();
    static readonly WndProcDel _wndProcDel = WndProc;
    static readonly string _pasta = AppDomain.CurrentDomain.BaseDirectory;
    static readonly int _tamHdr = Marshal.SizeOf(typeof(WAVEHDR));
    static readonly int _offFlags = Marshal.OffsetOf(typeof(WAVEHDR), "dwFlags").ToInt32();
    static readonly int _tamHeader = Marshal.SizeOf(typeof(RAWINPUTHEADER));
    static IntPtr _bufRaw, _hwnd, _hwo;
    static EventWaitHandle _sair, _cfg;
    static Mutex _mutex;
    static int _ultimoIdx = -1, _ultimaVar = -1, _ultimoTempo;
    static double _ganho = 1.0; // volume / 35

    delegate IntPtr WndProcDel(IntPtr h, uint msg, IntPtr w, IntPtr l);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WNDCLASS { public uint style; public IntPtr lpfnWndProc; public int cbClsExtra, cbWndExtra; public IntPtr hInstance, hIcon, hCursor, hbrBackground; public string lpszMenuName, lpszClassName; }
    [StructLayout(LayoutKind.Sequential)]
    struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public int x, y; }
    [StructLayout(LayoutKind.Sequential)]
    struct RAWINPUTDEVICE { public ushort usUsagePage, usUsage; public uint dwFlags; public IntPtr hwndTarget; }
    [StructLayout(LayoutKind.Sequential)]
    struct RAWINPUTHEADER { public uint dwType, dwSize; public IntPtr hDevice, wParam; }
    [StructLayout(LayoutKind.Sequential)]
    struct WAVEFORMATEX { public ushort wFormatTag, nChannels; public uint nSamplesPerSec, nAvgBytesPerSec; public ushort nBlockAlign, wBitsPerSample, cbSize; }
    [StructLayout(LayoutKind.Sequential)]
    struct WAVEHDR { public IntPtr lpData; public uint dwBufferLength, dwBytesRecorded; public IntPtr dwUser; public uint dwFlags, dwLoops; public IntPtr lpNext, reserved; }

    [DllImport("user32.dll", EntryPoint = "RegisterClassW", CharSet = CharSet.Unicode)] static extern ushort RegisterClassW(ref WNDCLASS wc);
    [DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32.dll", EntryPoint = "DefWindowProcW")] static extern IntPtr DefWindowProcW(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll", EntryPoint = "GetMessageW")] static extern int GetMessageW(out MSG msg, IntPtr h, uint min, uint max);
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG msg);
    [DllImport("user32.dll", EntryPoint = "DispatchMessageW")] static extern IntPtr DispatchMessageW(ref MSG msg);
    [DllImport("user32.dll", EntryPoint = "PostMessageW")] static extern bool PostMessageW(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern void PostQuitMessage(int code);
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, uint n, uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, IntPtr data, ref uint size, uint hdrSize);
    [DllImport("user32.dll")] static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, IntPtr fn);
    [DllImport("user32.dll")] static extern bool KillTimer(IntPtr h, IntPtr id);
    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string name);
    [DllImport("winmm.dll")] static extern uint waveOutOpen(out IntPtr h, uint dev, ref WAVEFORMATEX f, IntPtr cb, IntPtr inst, uint flags);
    [DllImport("winmm.dll")] static extern uint waveOutClose(IntPtr h);
    [DllImport("winmm.dll")] static extern uint waveOutReset(IntPtr h);
    [DllImport("winmm.dll")] static extern uint waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern uint waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern uint waveOutWrite(IntPtr h, IntPtr hdr, int size);

    [DllImport("kernel32.dll")] static extern bool SetProcessShutdownParameters(uint nivel, uint f);
    static int Main(string[] args)
    {
        SetProcessShutdownParameters(0x100, 0); // o Windows fecha os programas por ordem de nivel: por ultimo (0x100), um reinicio cancelado no meio nao chega aqui
        string a = args.Length > 0 ? args[0] : "";
        try
        {
            if (a == "--sair") Sinalizar("SomTeclas_Sair");
            else if (a == "--volume")
            {
                int v;
                if (args.Length < 2 || !int.TryParse(args[1], out v) || v < 0 || v > 100) return 1;
                File.WriteAllText(Path.Combine(_pasta, "config.txt"), "volume=" + v + "\r\n");
                Sinalizar("SomTeclas_Config");
            }
            else if (a == "--testar") Testar();
            else Executar();
        }
        catch (Exception ex) { LogErro(ex); }
        return 0;
    }

    static void Executar()
    {
        bool novo;
        _mutex = new Mutex(true, "SomTeclas_Instancia_v1", out novo);
        if (!novo) return;
        _ganho = LerVolume() / 35.0;
        CarregarSons();
        for (int i = 0; i < SLOTS; i++) { _hdrs[i] = Marshal.AllocHGlobal(_tamHdr); _dados[i] = Marshal.AllocHGlobal(TAM_SLOT); }
        _bufRaw = Marshal.AllocHGlobal(256);
        _sair = new EventWaitHandle(false, EventResetMode.AutoReset, "SomTeclas_Sair");
        _cfg = new EventWaitHandle(false, EventResetMode.AutoReset, "SomTeclas_Config");

        WNDCLASS wc = new WNDCLASS();
        wc.lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProcDel);
        wc.hInstance = GetModuleHandleW(null);
        wc.lpszClassName = "SomTeclasMsg";
        RegisterClassW(ref wc);
        _hwnd = CreateWindowExW(0, "SomTeclasMsg", "", 0, 0, 0, 0, 0, new IntPtr(-3), IntPtr.Zero, wc.hInstance, IntPtr.Zero);
        if (_hwnd == IntPtr.Zero) throw new InvalidOperationException("CreateWindowEx falhou");

        RAWINPUTDEVICE d = new RAWINPUTDEVICE();
        d.usUsagePage = 1; d.usUsage = 6; d.dwFlags = RIDEV_INPUTSINK; d.hwndTarget = _hwnd;
        if (!RegisterRawInputDevices(new RAWINPUTDEVICE[] { d }, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE))))
            throw new InvalidOperationException("RegisterRawInputDevices falhou");

        Thread t = new Thread(VigiarEventos);
        t.IsBackground = true;
        t.Start();

        MSG msg;
        while (GetMessageW(out msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessageW(ref msg);
        }
        Fechar();
        GC.KeepAlive(_mutex);
    }

    static void VigiarEventos()
    {
        while (true)
        {
            int i = WaitHandle.WaitAny(new WaitHandle[] { _sair, _cfg });
            PostMessageW(_hwnd, (uint)(i == 0 ? MSG_SAIR : MSG_CONFIG), IntPtr.Zero, IntPtr.Zero);
            if (i == 0) return;
        }
    }

    static IntPtr WndProc(IntPtr h, uint msg, IntPtr w, IntPtr l)
    {
        try
        {
            if (msg == WM_INPUT) TratarEntrada(l);
            else if (msg == WM_TIMER) { if (Environment.TickCount - _ultimoTempo >= OCIOSO_MS) Fechar(); }
            else if (msg == MSG_SAIR) PostQuitMessage(0);
            else if (msg == MSG_CONFIG) _ganho = LerVolume() / 35.0;
        }
        catch (Exception ex) { LogErro(ex); }
        return DefWindowProcW(h, msg, w, l);
    }

    static void TratarEntrada(IntPtr hRaw)
    {
        uint tam = 256;
        if (GetRawInputData(hRaw, RID_INPUT, _bufRaw, ref tam, (uint)_tamHeader) == uint.MaxValue) return;
        if (Marshal.ReadInt32(_bufRaw, 0) != RIM_TYPEKEYBOARD) return;
        int ko = _tamHeader;
        int vk = (ushort)Marshal.ReadInt16(_bufRaw, ko + 6);
        if (vk == 0 || vk >= 255) return;
        bool soltou = (Marshal.ReadInt16(_bufRaw, ko + 2) & 1) != 0;
        if (soltou) { _pressionada[vk] = false; return; }
        _ultimoTempo = Environment.TickCount;
        if (_pressionada[vk]) return; // repeticao automatica: ignora
        _pressionada[vk] = true;
        int cat = vk == 0x20 ? 1 : vk == 0x0D ? 2 : (vk == 0x08 || vk == 0x2E) ? 3 : 0;
        Tocar(cat);
    }

    static void Tocar(int cat)
    {
        if (_ganho <= 0) return;
        byte[] pcm = Render(cat);
        if (pcm == null) return; // som ausente: silencio
        if (_hwo == IntPtr.Zero && !Abrir()) return;
        int s = -1;
        for (int i = 0; i < SLOTS && s < 0; i++)
        {
            if (!_prep[i]) s = i;
            else if ((Marshal.ReadInt32(_hdrs[i], _offFlags) & WHDR_DONE) != 0)
            {
                waveOutUnprepareHeader(_hwo, _hdrs[i], _tamHdr);
                _prep[i] = false;
                s = i;
            }
        }
        if (s < 0) return; // buffers cheios: descarta o clique
        if (pcm.Length > TAM_SLOT) return;
        Marshal.Copy(pcm, 0, _dados[s], pcm.Length);
        WAVEHDR hd = new WAVEHDR();
        hd.lpData = _dados[s];
        hd.dwBufferLength = (uint)pcm.Length;
        Marshal.StructureToPtr(hd, _hdrs[s], false);
        if (waveOutPrepareHeader(_hwo, _hdrs[s], _tamHdr) != 0) return;
        _prep[s] = true;
        waveOutWrite(_hwo, _hdrs[s], _tamHdr);
    }

    static bool Abrir()
    {
        WAVEFORMATEX f = new WAVEFORMATEX();
        f.wFormatTag = 1; f.nChannels = 1; f.nSamplesPerSec = SR; f.nAvgBytesPerSec = SR * 2; f.nBlockAlign = 2; f.wBitsPerSample = 16;
        IntPtr h;
        if (waveOutOpen(out h, WAVE_MAPPER, ref f, IntPtr.Zero, IntPtr.Zero, 0) != 0) return false;
        _hwo = h;
        SetTimer(_hwnd, (IntPtr)TIMER_ID, 500, IntPtr.Zero);
        return true;
    }

    static void Fechar()
    {
        if (_hwo == IntPtr.Zero) return;
        KillTimer(_hwnd, (IntPtr)TIMER_ID);
        waveOutReset(_hwo);
        for (int i = 0; i < SLOTS; i++)
            if (_prep[i]) { waveOutUnprepareHeader(_hwo, _hdrs[i], _tamHdr); _prep[i] = false; }
        waveOutClose(_hwo);
        _hwo = IntPtr.Zero;
    }

    // Escolhe um som do grupo (normais ou graves) e uma variacao, sem repetir o par anterior.
    static byte[] Render(int cat)
    {
        int lo = cat == 0 ? 0 : 8, hi = cat == 0 ? 8 : 10;
        int[] disp = new int[hi - lo];
        int n = 0;
        for (int i = lo; i < hi; i++) if (_sons[i] != null) disp[n++] = i;
        if (n == 0) return null;
        int idx, v;
        do { idx = disp[_rng.Next(n)]; v = _rng.Next(TomV.Length); }
        while (idx == _ultimoIdx && v == _ultimaVar && n * TomV.Length > 1);
        _ultimoIdx = idx; _ultimaVar = v;
        double[] s = _sons[idx][v];
        double k = Math.Min(0.9, PICO_PADRAO * VolV[v] * _ganho / PICO_ARQUIVO);
        byte[] pcm = new byte[s.Length * 2];
        for (int i = 0; i < s.Length; i++)
        {
            short q = (short)Math.Round(Math.Max(-1.0, Math.Min(1.0, s[i] * k)) * 32767);
            pcm[2 * i] = (byte)(q & 0xFF);
            pcm[2 * i + 1] = (byte)((q >> 8) & 0xFF);
        }
        return pcm;
    }

    static void CarregarSons()
    {
        for (int i = 0; i < NOMES.Length; i++)
        {
            try
            {
                double[] s = LerWav(Path.Combine(_pasta, "sons", NOMES[i] + ".wav"));
                _sons[i] = new double[TomV.Length][];
                for (int v = 0; v < TomV.Length; v++) _sons[i][v] = Reamostrar(s, TomV[v]);
            }
            catch (Exception ex) { LogErro(ex); }
        }
    }

    // le WAV PCM 16 bits mono procurando o chunk "data"
    static double[] LerWav(string caminho)
    {
        byte[] b = File.ReadAllBytes(caminho);
        for (int i = 12; i + 8 <= b.Length; i++)
        {
            if (b[i] == 'd' && b[i + 1] == 'a' && b[i + 2] == 't' && b[i + 3] == 'a')
            {
                int len = Math.Min(BitConverter.ToInt32(b, i + 4), b.Length - (i + 8));
                double[] s = new double[len / 2];
                for (int k = 0; k < s.Length; k++) s[k] = BitConverter.ToInt16(b, i + 8 + 2 * k) / 32768.0;
                return s;
            }
        }
        throw new InvalidDataException("WAV sem chunk data: " + Path.GetFileName(caminho));
    }

    // troca de tom por reamostragem linear (tom > 1 = mais agudo e mais curto)
    static double[] Reamostrar(double[] s, double tom)
    {
        int n = (int)(s.Length / tom);
        double[] o = new double[n];
        for (int i = 0; i < n; i++)
        {
            double p = i * tom;
            int j = (int)p;
            double f = p - j;
            o[i] = j + 1 < s.Length ? s[j] * (1 - f) + s[j + 1] * f : s[s.Length - 1];
        }
        return o;
    }

    static void Testar()
    {
        _ganho = LerVolume() / 35.0;
        CarregarSons();
        int[] cats = { 0, 0, 0, 1, 0, 0, 0, 2, 0, 0, 3, 0 };
        using (MemoryStream ms = new MemoryStream())
        {
            for (int i = 0; i < cats.Length; i++)
            {
                byte[] c = Render(cats[i]) ?? new byte[0];
                ms.Write(c, 0, c.Length);
                int pausa = (int)((0.15 + _rng.NextDouble() * 0.10) * SR) * 2;
                ms.Write(new byte[pausa], 0, pausa);
            }
            byte[] pcm = ms.ToArray();
            using (FileStream fs = new FileStream(Path.Combine(_pasta, "teste.wav"), FileMode.Create))
            using (BinaryWriter w = new BinaryWriter(fs))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + pcm.Length); w.Write(Encoding.ASCII.GetBytes("WAVE"));
                w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
                w.Write(SR); w.Write(SR * 2); w.Write((short)2); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(pcm.Length); w.Write(pcm);
            }
        }
    }

    static int LerVolume()
    {
        try
        {
            string caminho = Path.Combine(_pasta, "config.txt");
            if (File.Exists(caminho))
                foreach (string linha in File.ReadAllLines(caminho))
                {
                    string l = linha.Trim();
                    int v;
                    if (l.StartsWith("volume=", StringComparison.Ordinal) && int.TryParse(l.Substring(7), out v))
                        return Math.Max(0, Math.Min(100, v));
                }
        }
        catch (Exception) { }
        return 25; // volume padrao discreto
    }

    static void Sinalizar(string nome)
    {
        try { using (EventWaitHandle e = EventWaitHandle.OpenExisting(nome)) e.Set(); }
        catch (Exception) { }
    }

    static void LogErro(Exception ex)
    {
        try
        {
            File.AppendAllText(Path.Combine(_pasta, "erro.log"),
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + ex.GetType().Name + ": " + ex.Message + "\r\n");
        }
        catch (Exception) { }
    }
}
