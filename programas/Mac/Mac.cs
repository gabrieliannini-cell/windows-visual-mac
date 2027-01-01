using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// Barra, dock e calendario no estilo do Mac, sem depender de outro programa. So usa o que ja vem no Windows.
//   Mac.exe                abre
//   Mac.exe --sair         fecha e devolve a barra de tarefas
//   Mac.exe --teste        testes de logica, sem janelas (codigo de saida = falhas)
//   Mac.exe --prova PASTA  desenha dock, barra e calendario em PNG, sem mostrar nada na tela
//   Mac.exe --fundo-teste VIDEO   toca o video numa janela comum por 8 s (codigo de saida 0 = andou)
//   Mac.exe --com-barra    nao esconde a barra de tarefas do Windows
static class Mac
{
    public static readonly string Dados = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VisualMac");
    const string Unica = @"Local\VisualMacInstancia", Sinal = @"Local\VisualMacSair", SinalIniciar = @"Local\VisualMacIniciar", SinalAjustes = @"Local\VisualMacAjustes";
    static int falhas, guardaPid;
    static bool comBarra; // aberto com --com-barra
    static FontFamily fonte;
    public const string Versao = "3.4.1";

    // Fonte Inter (OFL), embutida no .exe. O WPF so le fonte de arquivo, entao ela sai para a pasta de dados.
    public static FontFamily Fonte
    {
        get
        {
            if (fonte != null) return fonte;
            try
            {
                string d = Path.Combine(Dados, "fontes"); Directory.CreateDirectory(d);
                foreach (string n in new[] { "Regular", "Medium", "SemiBold", "Bold" })
                {
                    string arq = Path.Combine(d, "InterMac-" + n + ".ttf");
                    using (Stream s = typeof(Mac).Assembly.GetManifestResourceStream("InterMac-" + n + ".ttf"))
                        if (!File.Exists(arq) || new FileInfo(arq).Length != s.Length) using (FileStream f = File.Create(arq)) s.CopyTo(f);
                }
                fonte = new FontFamily(new Uri(d + "\\"), "./#Inter Mac, Segoe UI Variable Display, Segoe UI");
            }
            catch (Exception e) { Log("fonte: " + e.Message); fonte = new FontFamily("Segoe UI Variable Display, Segoe UI"); }
            return fonte;
        }
    }

    // So a guarda passa por aqui: o resto fica em Roda, para o JIT nao carregar o WPF so para compilar o Main.
    [DllImport("kernel32.dll")] static extern bool SetProcessShutdownParameters(uint nivel, uint f);
    [DllImport("kernel32.dll")] static extern bool GetProcessShutdownParameters(out uint nivel, out uint f);
    [STAThread]
    static int Main(string[] a)
    {
        SetProcessShutdownParameters(0x100, 0); // o Windows fecha os programas por ordem de nivel: por ultimo (0x100), um reinicio cancelado no meio nao chega aqui
        if (a.Length == 2 && a[0] == "--guarda") return Guarda(int.Parse(a[1]));
        return Roda(a);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Roda(string[] a)
    {
        // Pedidos ao programa que ja esta aberto (atalhos e gestos); 1 = nao esta aberto
        if (a.Length == 1 && (a[0] == "--iniciar" || a[0] == "--ajustes"))
        {
            try { using (EventWaitHandle e = EventWaitHandle.OpenExisting(a[0] == "--iniciar" ? SinalIniciar : SinalAjustes)) e.Set(); return 0; }
            catch (Exception) { return 1; }
        }
        if (Array.IndexOf(a, "--sair") >= 0)
        {
            try { using (EventWaitHandle e = EventWaitHandle.OpenExisting(Sinal)) e.Set(); return 0; }
            catch { Win.DevolveOpacidade(); if (File.Exists(Win.EstadoBarra)) Win.DevolveBarra(); return 1; } // nao estava rodando; se morreu sem a guarda, devolve a barra agora
        }
        if (Array.IndexOf(a, "--teste") >= 0) { Dock.Teste(); Barra.Teste(); Fundo.Teste(); Widgets.Teste(); Central.Teste(); Iniciar.Teste(); Ajustes.Teste(); uint nivel, f; if (!GetProcessShutdownParameters(out nivel, out f) || nivel != 0x100) { Console.WriteLine("FALHA ordem de desligamento"); falhas++; } return falhas; }
        if (a.Length >= 2 && a[0] == "--fundo-teste") { Directory.CreateDirectory(Dados); return Fundo.Prova(a[1], Array.IndexOf(a, "--bateria") == 2); }
        Directory.CreateDirectory(Dados);
        Application app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        int p = Array.IndexOf(a, "--prova");
        if (p >= 0 && p + 1 < a.Length)
        {
            Directory.CreateDirectory(a[p + 1]);
            Dock.Prova(a[p + 1]); Barra.Prova(a[p + 1]); Widgets.Prova(a[p + 1]); Central.Prova(a[p + 1]); Iniciar.Prova(a[p + 1]); Ajustes.Prova(a[p + 1]);
            return 0;
        }
        if (a.Length >= 2 && a[0] == "--espera") Espera(a[1]); // reinicio: espera o processo anterior e a guarda antes do Mutex
        bool nova;
        using (Mutex m = new Mutex(true, Unica, out nova))
        {
            if (!nova) { if (a.Length >= 2 && a[0] == "--espera") Log("reinicio: a instancia anterior nao fechou a tempo"); return 0; }
            Log("aberto, versao " + Versao);
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { Log(e.Exception.ToString()); e.Handled = true; };
            EventWaitHandle sair = new EventWaitHandle(false, EventResetMode.AutoReset, Sinal);
            WaitHandle[] pedidos = { sair, new EventWaitHandle(false, EventResetMode.AutoReset, SinalIniciar), new EventWaitHandle(false, EventResetMode.AutoReset, SinalAjustes) };
            Action[] fazer = { app.Shutdown, Iniciar.Alterna, Ajustes.Alterna };
            Thread t = new Thread(delegate() { for (int i = 1; i != 0; ) { i = WaitHandle.WaitAny(pedidos); app.Dispatcher.BeginInvoke(fazer[i]); } });
            t.IsBackground = true; t.Start();
            comBarra = Array.IndexOf(a, "--com-barra") >= 0;
            bool esconder = !comBarra && Ajustes.Ligado("esconder-barra");
            try
            {
                if (esconder) // se este processo morrer, a guarda devolve a barra de tarefas
                {
                    guardaPid = Process.Start(new ProcessStartInfo(typeof(Mac).Assembly.Location, "--guarda " + Process.GetCurrentProcess().Id) { UseShellExecute = false }).Id;
                    Win.LiberaEspaco();
                    Win.Escondendo = true; Win.BarraNativa(false);
                    DispatcherTimer r = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; // o Explorer reabre a barra quando reinicia
                    r.Tick += delegate { if (!Win.UsandoBandeja()) Win.BarraNativa(false); };
                    r.Start();
                }
                else if (!comBarra && File.Exists(Win.EstadoBarra)) Win.DevolveBarra(); // sobrou escondida de uma queda
                Win.Vigiar(); Win.CarregaTranslucidas();
                Fundo.Abrir(); Dock.Abrir(); Barra.Abrir(); Widgets.AoClicarCalendario = Agenda.Alterna;
                if (Ajustes.Ligado("widgets")) Widgets.Abrir();
                Central.Prepara(); Iniciar.Prepara();
                app.Run();
            }
            catch (Exception e) { Log(e.ToString()); return 1; }
            finally { Win.SoltaGanchos(); Iniciar.SoltaGancho(); Win.DevolveOpacidade(); Log("fechado"); Win.Escondendo = false; if (esconder) Win.DevolveBarra(); try { Fundo.Fechar(); } catch (Exception e) { Log("fundo, ao sair: " + e.Message); } }
        }
        return 0;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Guarda(int pid)
    {
        try { Process.GetProcessById(pid).WaitForExit(); } catch (ArgumentException) { }
        Win.DevolveOpacidade(); Win.DevolveBarra();
        return 0;
    }

    // Reinicio dos ajustes: este processo sai (o finally devolve a barra) e um Mac.exe novo espera ele e a guarda.
    public static void Reinicia()
    {
        Process.Start(new ProcessStartInfo(typeof(Mac).Assembly.Location, "--espera " + Process.GetCurrentProcess().Id + (guardaPid > 0 ? "," + guardaPid : "") + (comBarra ? " --com-barra" : "")) { UseShellExecute = false });
        Application.Current.Shutdown();
    }

    // Espera os PIDs dados (separados por virgula), no maximo 15 s no total.
    static void Espera(string pids)
    {
        DateTime fim = DateTime.Now.AddSeconds(15);
        foreach (string s in pids.Split(','))
        {
            int pid;
            if (!int.TryParse(s, out pid) || pid <= 0) continue;
            try { Process.GetProcessById(pid).WaitForExit(Math.Max(0, (int)(fim - DateTime.Now).TotalMilliseconds)); }
            catch (Exception) { } // ja saiu
        }
    }

    public static void Confere(bool ok, string nome) { Console.WriteLine((ok ? "ok    " : "FALHA ") + nome); if (!ok) falhas++; }

    public static void Log(string s)
    {
        try
        {
            string f = Path.Combine(Dados, "mac.log");
            if (File.Exists(f) && new FileInfo(f).Length > 200 * 1024) File.Delete(f);
            File.AppendAllText(f, DateTime.Now.ToString("s") + " " + s + Environment.NewLine);
        }
        catch { }
    }

    // Abre um programa, atalho, pasta ou endereco (shell:AppsFolder\..., ms-settings:...). Nunca derruba o programa.
    public static void Abre(string alvo, string args = "")
    {
        try { Process.Start(new ProcessStartInfo(alvo, args) { UseShellExecute = true }); }
        catch (Exception e) { Log("abrir " + alvo + ": " + e.Message); }
    }

    // Desenha um elemento fora da tela e grava em PNG (para --prova).
    public static void Grava(FrameworkElement e, string arquivo, double escala = 2)
    {
        e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        e.Arrange(new Rect(e.DesiredSize));
        e.UpdateLayout();
        RenderTargetBitmap b = new RenderTargetBitmap((int)Math.Ceiling(e.ActualWidth * escala), (int)Math.Ceiling(e.ActualHeight * escala), 96 * escala, 96 * escala, PixelFormats.Pbgra32);
        b.Render(e);
        PngBitmapEncoder p = new PngBitmapEncoder();
        p.Frames.Add(BitmapFrame.Create(b));
        using (FileStream f = File.Create(arquivo)) p.Save(f);
    }
}

sealed class Janela
{
    public IntPtr H; public string Exe = "", Aumid = "", Titulo = ""; public bool Minimizada, Ativa;
}

// Tudo que fala com o Windows e e usado por mais de uma tela.
static class Win
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cb; public RECT Tela, Util; public uint F; }
    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct PROPERTYKEY { public Guid F; public uint Id; }
    [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public ushort Vt, A, B, C; public IntPtr P, P2; }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore { int GetCount(out uint n); int GetAt(uint i, out PROPERTYKEY k); [PreserveSig] int GetValue(ref PROPERTYKEY k, out PROPVARIANT v); }
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE s, int f, out IntPtr bmp); }

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem { void BindToHandler(); void GetParent(); [PreserveSig] int GetDisplayName(uint tipo, [MarshalAs(UnmanagedType.LPWStr)] out string nome); }
    [StructLayout(LayoutKind.Sequential)] struct APPBARDATA { public int cb; public IntPtr H; public uint Msg, Borda; public RECT R; public IntPtr L; }

    delegate bool EnumProc(IntPtr h, IntPtr l);
    delegate void EvProc(IntPtr k, uint ev, IntPtr h, int o, int c, uint t, uint ms);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetLong(IntPtr h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetLong(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int c);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr d, string c, string n);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, EvProc f, uint p, uint t, uint fl);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte sc, uint f, UIntPtr x);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, uint p);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, uint f, StringBuilder s, ref int n);
    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid g, out IPropertyStore s);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string n, IntPtr b, ref Guid g, out IShellItemImageFactory f);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string n, IntPtr b, ref Guid g, out IShellItem f);
    [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint m, ref APPBARDATA d);
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT v);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);

    // Avisa (na thread da interface, no maximo a cada 120 ms) que alguma janela abriu, fechou, mudou de foco, titulo ou tamanho.
    public static event Action Mudou;
    static EvProc ev;
    public static bool Escondendo;
    public static void Vigiar()
    {
        DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        t.Tick += delegate { t.Stop(); if (Mudou != null) Mudou(); };
        ev = delegate(IntPtr k, uint e, IntPtr h, int o, int c, uint th, uint ms)
        {
            // Alt+Tab e avisos fazem o Explorer mostrar a barra dele: esconde na hora, sem esperar o relogio de 3 s
            if (e == 0x8002 && o == 0 && Escondendo && Texto(h, true).EndsWith("TrayWnd") && !UsandoBandeja()) BarraNativa(false);
            if (o == 0 && h != IntPtr.Zero && !t.IsEnabled) t.Start();
        };
        foreach (uint e in new uint[] { 3 /*foco*/, 0xB /*fim do arrasto*/, 0x16, 0x17 /*minimizar*/, 0x8001 /*destruir*/, 0x8002, 0x8003 /*mostrar e esconder*/, 0x800B /*posicao*/, 0x800C /*nome*/, 0x8017, 0x8018 /*cloak*/ })
            ganchos.Add(SetWinEventHook(e, e, IntPtr.Zero, ev, 0, 0, 2 /*fora do proprio processo*/));
    }

    // Um aviso do Windows que chega com o .NET ja fechando derruba o processo (0xc0020001): solta antes de sair.
    static readonly List<IntPtr> ganchos = new List<IntPtr>();
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr k);
    public static void SoltaGanchos() { foreach (IntPtr k in ganchos) UnhookWinEvent(k); ganchos.Clear(); }

    public static string Texto(IntPtr h, bool classe) { StringBuilder s = new StringBuilder(512); if (classe) GetClassName(h, s, 512); else GetWindowText(h, s, 512); return s.ToString(); }

    static string ExeDe(IntPtr h)
    {
        uint pid; GetWindowThreadProcessId(h, out pid);
        IntPtr p = OpenProcess(0x1000, false, pid);
        if (p == IntPtr.Zero) return "";
        try { StringBuilder s = new StringBuilder(1024); int n = 1024; return QueryFullProcessImageName(p, 0, s, ref n) ? s.ToString() : ""; }
        finally { CloseHandle(p); }
    }

    // Aplicativo da Store sem AUMID na janela (Claude, por exemplo): a identidade esta no processo.
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr p, ref uint n, StringBuilder s);
    static string AumidDoProcesso(IntPtr h)
    {
        uint pid, n = 512; GetWindowThreadProcessId(h, out pid);
        IntPtr p = OpenProcess(0x1000, false, pid);
        if (p == IntPtr.Zero) return "";
        try { StringBuilder s = new StringBuilder(512); return GetApplicationUserModelId(p, ref n, s) == 0 ? s.ToString() : ""; }
        finally { CloseHandle(p); }
    }

    static string AumidDe(IntPtr h)
    {
        Guid g = new Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"); IPropertyStore s;
        if (SHGetPropertyStoreForWindow(h, ref g, out s) != 0) return "";
        PROPERTYKEY k = new PROPERTYKEY { F = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 }; PROPVARIANT v = new PROPVARIANT();
        try { return s.GetValue(ref k, out v) == 0 && v.Vt == 31 ? Marshal.PtrToStringUni(v.P) : ""; }
        finally { PropVariantClear(ref v); Marshal.ReleaseComObject(s); }
    }

    // Janelas que apareceriam na barra de tarefas, da frente para tras.
    public static List<Janela> Janelas()
    {
        List<Janela> l = new List<Janela>(); IntPtr frente = GetForegroundWindow();
        EnumWindows(delegate(IntPtr h, IntPtr x)
        {
            long ex = GetLong(h, -20).ToInt64(); int oculta;
            if (!IsWindowVisible(h) || (ex & 0x80) != 0 || (GetWindow(h, 4) != IntPtr.Zero && (ex & 0x40000) == 0)) return true;
            if (DwmGetWindowAttribute(h, 14, out oculta, 4) == 0 && oculta != 0) return true;
            string t = Texto(h, false), c = Texto(h, true);
            if (t == "" || c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Windows.UI.Core.CoreWindow") return true;
            string id = AumidDe(h);
            l.Add(new Janela { H = h, Titulo = t, Exe = ExeDe(h), Aumid = id != "" ? id : AumidDoProcesso(h), Minimizada = IsIconic(h), Ativa = h == frente && !IsIconic(h) }); // minimizada pode continuar em primeiro plano
            return true;
        }, IntPtr.Zero);
        return l;
    }

    // Janela inteira levemente translucida nos apps padrao do Windows (o fundo sozinho nao da para mudar de fora).
    // Fotos, Camera, Paint e o tocador ficam de fora para nao lavar as imagens.
    // Escolhas em ajustes.txt: transparencia=nao, transparencia-nivel=0..100 e transparencia-<app>=nao.
    public const int NivelPadrao = 29; // opacidade 210 de 255
    static byte opacidade = Alfa(NivelPadrao);
    public static readonly string[] AppsTranslucidos = { "explorador", "calculadora", "notas", "relogio", "loja", "configuracoes" };
    static readonly string[] IdsTranslucidos = { "CabinetWClass" /*classe, nao AUMID*/, "Microsoft.WindowsCalculator_", "Microsoft.WindowsNotepad_", "Microsoft.WindowsAlarms_", "Microsoft.WindowsStore_", "windows.immersivecontrolpanel_" };
    static readonly List<string> ativos = new List<string>();

    // 0 = opaca; 100 = opacidade 100 de 255, ainda legivel.
    public static byte Alfa(int nivel) { return (byte)Math.Round(255 - Math.Max(0, Math.Min(100, nivel)) * 1.55); }

    public static void CarregaTranslucidas()
    {
        ativos.Clear();
        opacidade = Alfa(Ajustes.Nivel());
        if (Ajustes.Ligado("transparencia"))
            for (int i = 0; i < AppsTranslucidos.Length; i++) if (Ajustes.Ligado("transparencia-" + AppsTranslucidos[i])) ativos.Add(IdsTranslucidos[i]);
    }

    // Depois de mudar uma escolha: devolve tudo e aplica de novo, sem reiniciar.
    public static void RefazTranslucidas() { DevolveOpacidade(); recusadas.Clear(); CarregaTranslucidas(); Translucidas(Janelas()); }

    // Enquanto o controle deslizante anda: so troca a opacidade das janelas ja marcadas.
    public static void MudaNivel(int nivel)
    {
        opacidade = Alfa(nivel);
        EnumWindows(delegate(IntPtr h, IntPtr x) { if (GetProp(h, Marca) != IntPtr.Zero) SetLayeredWindowAttributes(h, 0, opacidade, 2); return true; }, IntPtr.Zero);
    }

    // A marca fica na propria janela: se este processo cair, a guarda (ou a proxima abertura) acha e devolve.
    const string Marca = "VisualMacOpacidade";
    static readonly HashSet<IntPtr> recusadas = new HashSet<IntPtr>(); // nao tenta de novo: piscaria a cada volta
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint cor, byte alfa, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string n, IntPtr v);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h, string n);

    // Recebe a lista que o dock ja montou, para nao varrer as janelas outra vez.
    public static void Translucidas(List<Janela> janelas)
    {
        if (ativos.Count == 0) return;
        foreach (Janela j in janelas)
        {
            long ex = GetLong(j.H, -20).ToInt64();
            if ((ex & 0x80000) != 0 || recusadas.Contains(j.H)) continue; // ja aplicado, ou a janela cuida da propria transparencia
            if (!ativos.Exists(delegate(string a) { return j.Aumid.StartsWith(a, StringComparison.OrdinalIgnoreCase); }) && !(ativos.Contains("CabinetWClass") && Texto(j.H, true) == "CabinetWClass")) continue;
            if (SetProp(j.H, Marca, (IntPtr)1))
            {
                SetLong(j.H, -20, (IntPtr)(ex | 0x80000));
                if (SetLayeredWindowAttributes(j.H, 0, opacidade, 2)) continue;
                Opaca(j.H); // com o estilo e sem a opacidade, a janela ficaria invisivel
            }
            recusadas.Add(j.H);
        }
    }

    static void Opaca(IntPtr h) { SetLong(h, -20, (IntPtr)(GetLong(h, -20).ToInt64() & ~0x80000L)); RemoveProp(h, Marca); }

    public static void DevolveOpacidade()
    {
        EnumWindows(delegate(IntPtr h, IntPtr x) { if (GetProp(h, Marca) != IntPtr.Zero) Opaca(h); return true; }, IntPtr.Zero);
    }

    // Alguma janela maximizada ou em tela cheia cobre o monitor desta tela? Entao barra e dock saem do caminho.
    public static bool Coberta(Window w)
    {
        IntPtr m = MonitorFromWindow(new WindowInteropHelper(w).Handle, 1), f = GetForegroundWindow();
        MONITORINFO i = new MONITORINFO(); i.cb = Marshal.SizeOf(i);
        if (!GetMonitorInfo(m, ref i)) return false;
        if (Cobre(f, m, i.Util)) return true; // tela cheia sem titulo nao entra em Janelas()
        foreach (Janela j in Janelas()) if (Cobre(j.H, m, i.Util)) return true;
        return false;
    }

    // Alguma janela aberta entra neste retangulo da tela (em pixels)? Encaixada de lado nao esta maximizada, mas vai ate o topo.
    public static bool Invade(double l, double t, double r, double b)
    {
        foreach (Janela j in Janelas())
        {
            RECT w;
            if (!j.Minimizada && GetWindowRect(j.H, out w) && w.L < r && w.R > l && w.T < b && w.B > t) return true;
        }
        return false;
    }

    static bool Cobre(IntPtr h, IntPtr m, RECT u)
    {
        RECT r; string c;
        if (h == IntPtr.Zero || !IsWindowVisible(h) /*fechada para a bandeja continua em primeiro plano*/ || IsIconic(h) || MonitorFromWindow(h, 2) != m || !GetWindowRect(h, out r) || r.L > u.L || r.T > u.T || r.R < u.R || r.B < u.B) return false;
        c = Texto(h, true);
        return c != "Progman" && c != "WorkerW" && c != "Shell_TrayWnd" && c != "BolinhasOverlay";
    }

    // O Windows so deixa ir para a frente quem recebeu a ultima entrada: se recusar, uma tecla neutra (0xE8) nossa da esse direito.
    public static void Traz(IntPtr h)
    {
        if (IsIconic(h)) ShowWindowAsync(h, 9);
        SetForegroundWindow(h);
        if (GetForegroundWindow() == h) return;
        Teclas(0xE8); SetForegroundWindow(h);
    }
    public static void Minimiza(IntPtr h) { ShowWindowAsync(h, 6); }
    public static void Fecha(IntPtr h) { PostMessage(h, 0x112, (IntPtr)0xF060, IntPtr.Zero); }

    // Aperta uma combinacao de teclas, por exemplo Teclas(0x5B, 0x41) para Win+A.
    public static void Teclas(params byte[] vk)
    {
        foreach (byte k in vk) keybd_event(k, 0, 0, UIntPtr.Zero);
        for (int i = vk.Length - 1; i >= 0; i--) keybd_event(vk[i], 0, 2, UIntPtr.Zero);
    }

    // Janela de enfeite: nao rouba o foco e nao aparece no Alt+Tab. Chame depois de criar e antes de mostrar.
    public static void Enfeite(Window w)
    {
        w.WindowStyle = WindowStyle.None; w.AllowsTransparency = true; w.Background = Brushes.Transparent; w.ResizeMode = ResizeMode.NoResize;
        w.ShowInTaskbar = false; w.ShowActivated = false; w.WindowStartupLocation = WindowStartupLocation.Manual;
        w.SourceInitialized += delegate { IntPtr h = new WindowInteropHelper(w).Handle; SetLong(h, -20, (IntPtr)(GetLong(h, -20).ToInt64() | 0x8000000 | 0x80)); };
    }

    // Icone grande de um .exe, .lnk, pasta ou "shell:AppsFolder\AUMID". null se nao existir.
    // log=false: o alvo (ex.: arquivo recente) nao vai para o log em caso de erro.
    public static ImageSource Icone(string alvo, int px, bool log = true)
    {
        IntPtr b = IntPtr.Zero; IShellItemImageFactory f = null;
        try
        {
            Guid g = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b");
            if (SHCreateItemFromParsingName(alvo, IntPtr.Zero, ref g, out f) != 0 || f.GetImage(new SIZE { W = px, H = px }, 4 /*so icone*/, out b) != 0) return null;
            BitmapSource s = Imaging.CreateBitmapSourceFromHBitmap(b, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            s.Freeze(); return s;
        }
        catch (Exception e) { if (log) Mac.Log("icone " + alvo + ": " + e.Message); return null; }
        finally { if (b != IntPtr.Zero) DeleteObject(b); if (f != null) Marshal.ReleaseComObject(f); }
    }

    // Nome que a pessoa reconhece: "Explorador de Arquivos", "Google Chrome", "Configuracoes".
    public static string Nome(string alvo)
    {
        string n = "";
        try
        {
            if (alvo.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = !File.Exists(alvo) ? "" : FileVersionInfo.GetVersionInfo(alvo).FileDescription;
            else
            {
                Guid g = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"); IShellItem i;
                if (SHCreateItemFromParsingName(alvo, IntPtr.Zero, ref g, out i) == 0) { i.GetDisplayName(0, out n); Marshal.ReleaseComObject(i); }
                if (n != null && n.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4);
            }
        }
        catch (Exception e) { Mac.Log("nome " + alvo + ": " + e.Message); }
        return string.IsNullOrEmpty(n) ? Path.GetFileNameWithoutExtension(alvo.Replace("\"", "")) : n; // Path recusa aspas
    }

    // Escondida, a barra nativa ainda reserva a faixa dela; em "ocultar automaticamente" o espaco volta para as janelas.
    // O estado original fica em arquivo: se o computador desligar no meio, a proxima abertura ainda sabe devolver.
    public static string EstadoBarra { get { return Path.Combine(Mac.Dados, "barra-nativa.txt"); } }

    static int ModoBarra(int novo) // -1 so consulta; bit 1 = ocultar automaticamente
    {
        APPBARDATA d = new APPBARDATA(); d.cb = Marshal.SizeOf(d); d.H = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null);
        if (novo >= 0) { d.L = (IntPtr)novo; SHAppBarMessage(10 /*SETSTATE*/, ref d); }
        return (int)SHAppBarMessage(4 /*GETSTATE*/, ref d).ToInt64();
    }

    public static void LiberaEspaco()
    {
        try
        {
            if (!File.Exists(EstadoBarra)) File.WriteAllText(EstadoBarra, ModoBarra(-1).ToString());
            if ((ModoBarra(-1) & 1) == 0) ModoBarra(1);
        }
        catch (Exception e) { Mac.Log("espaco da barra: " + e.Message); }
    }

    // Devolve o modo e mostra a barra, uma vez so. Nunca insistir alternando o modo: cada troca muda a area util
    // e faz todas as janelas pularem, e outro programa (Seelen UI) pode estar escondendo a barra de proposito.
    public static void DevolveBarra()
    {
        int antes;
        if (!File.Exists(EstadoBarra)) return; // ja devolvida
        // Explorer reiniciando: espera a barra existir. Se nao voltar (logoff), o arquivo fica para a proxima abertura.
        for (int i = 0; FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null) == IntPtr.Zero; i++) { if (i == 20) return; System.Threading.Thread.Sleep(500); }
        try { if (!int.TryParse(File.ReadAllText(EstadoBarra), out antes)) antes = 0; }
        catch (Exception e) { Mac.Log("estado da barra: " + e.Message); antes = 0; }
        if (ModoBarra(-1) != antes) ModoBarra(antes);
        BarraNativa(true);
        try { File.Delete(EstadoBarra); } catch (Exception e) { Mac.Log("estado da barra: " + e.Message); }
    }

    // Win+B so funciona com a barra visivel: mostra (ela segue em ocultar automaticamente) e o relogio a esconde depois do uso.
    static DateTime bandejaAte;
    public static void Bandeja() { bandejaAte = DateTime.UtcNow.AddSeconds(4); BarraNativa(true); Teclas(0x5B, 0x42); }
    public static bool UsandoBandeja()
    {
        if (DateTime.UtcNow < bandejaAte) return true;
        if (bandejaAte == new DateTime()) return false;
        string c = Texto(GetForegroundWindow(), true);
        if (c == "Shell_TrayWnd" || c == "NotifyIconOverflowWindow" || c == "TopLevelWindowForOverflowXamlIsland") return true;
        bandejaAte = new DateTime(); return false;
    }

    // Jogo ou video em tela cheia na frente (maximizada nao conta).
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    public static bool TelaCheia()
    {
        IntPtr h = GetForegroundWindow();
        System.Drawing.Rectangle p = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
        return !IsZoomed(h) && Cobre(h, MonitorFromWindow(h, 2), new RECT { L = p.Left, T = p.Top, R = p.Right, B = p.Bottom });
    }

    public static void BarraNativa(bool mostrar)
    {
        IntPtr h = IntPtr.Zero;
        foreach (string c in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
            while ((h = FindWindowEx(IntPtr.Zero, h, c, null)) != IntPtr.Zero) if (IsWindowVisible(h) != mostrar) ShowWindow(h, mostrar ? 8 /*sem ativar*/ : 0);
    }
}
