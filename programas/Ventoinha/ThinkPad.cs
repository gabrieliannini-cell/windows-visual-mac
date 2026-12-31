// Ventoinha de ThinkPads de 2008 a 2014 (EXPERIMENTAL: nunca testado num ThinkPad de verdade).
// Fala com o Embedded Controller pelo driver PawnIO. So aumenta a refrigeracao ou volta ao automatico.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

struct Leitura { public byte Ctrl; public int Rpm; public int Temp; }

interface IPortas { byte Ler(byte porta); void Escrever(byte porta, byte valor); }

class EcException : Exception { public EcException(string m) : base(m) { } }

// Protocolo ACPI do EC, com o mutex Access_EC em cada transacao.
class Ec {
    readonly IPortas p;
    readonly Mutex m;
    public Ec(IPortas p, Mutex m) { this.p = p; this.m = m; }

    T Transacao<T>(Func<T> f) {
        for (int i = 1; ; i++) {
            bool tomou;
            try { tomou = m.WaitOne(1000); } catch (AbandonedMutexException) { tomou = true; }
            if (!tomou) throw new EcException("mutex Access_EC ocupado");
            try { return f(); }
            catch (EcException) { if (i >= 3) throw; }
            finally { m.ReleaseMutex(); }
        }
    }

    // Espera o bit do status (1 = OBF, 2 = IBF) ficar com o valor pedido, ate 100 ms.
    void Espera(byte bit, bool alvo) {
        var sw = Stopwatch.StartNew();
        while (((p.Ler(0x66) & bit) != 0) != alvo) {
            if (sw.ElapsedMilliseconds >= 100) throw new EcException("EC nao respondeu");
            Thread.Sleep(1);
        }
    }

    public byte Ler(byte reg) {
        return Transacao(() => {
            Espera(2, false); p.Escrever(0x66, 0x80);
            Espera(2, false); p.Escrever(0x62, reg);
            Espera(1, true); return p.Ler(0x62);
        });
    }

    // Unica escrita: so 0x07 (maximo) e 0x80 (automatico), sempre no 0x2F.
    public void Escreve(byte valor) {
        if (valor != 0x07 && valor != 0x80) throw new ArgumentException("so 0x07 ou 0x80");
        Transacao(() => {
            Espera(2, false); p.Escrever(0x66, 0x81);
            Espera(2, false); p.Escrever(0x62, 0x2F);
            Espera(2, false); p.Escrever(0x62, valor);
            Espera(2, false); return 0;
        });
    }
}

// Decide o nivel a cada volta: liga em 65 C, solta abaixo de 58 C.
// O nivel 7 nao e o teto: muito quente (80 C, ate cair de 75 C) o firmware manda, porque pode girar mais que isso.
class Controle {
    public bool Quente, Critico;
    public int Falhas;
    public bool Desistir { get { return Falhas >= 3; } }
    // Falhas so zera quando a volta inteira deu certo (Certo), senao a escrita poderia falhar para sempre.
    public void Certo() { Falhas = 0; }
    public byte Passo(bool ok, int temp) {
        if (!ok) { Falhas++; Quente = false; return 0x80; }
        if (temp >= 65) Quente = true; else if (temp < 58) Quente = false;
        if (temp >= 80) Critico = true; else if (temp < 75) Critico = false;
        return Quente && !Critico ? (byte)0x07 : (byte)0x80;
    }
}

// Driver PawnIO, carregado pelo caminho completo.
class PawnPortas : IPortas, IDisposable {
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int OpenFn(out IntPtr h);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int LoadFn(IntPtr h, byte[] blob, UIntPtr tam);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int ExecFn(IntPtr h, [MarshalAs(UnmanagedType.LPStr)] string nome, ulong[] entrada, UIntPtr nEntrada, ulong[] saida, UIntPtr nSaida, out UIntPtr devolvidos);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CloseFn(IntPtr h);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibrary(string caminho);
    [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr modulo, string nome);
    [DllImport("kernel32")] static extern bool FreeLibrary(IntPtr modulo);

    IntPtr lib, h;
    OpenFn abrir; LoadFn carregar; ExecFn exec; CloseFn fechar;

    public PawnPortas(string dll, string modulo) {
        lib = LoadLibrary(dll);
        if (lib == IntPtr.Zero) throw new EcException("nao consegui carregar " + dll);
        abrir = Fn<OpenFn>("pawnio_open"); carregar = Fn<LoadFn>("pawnio_load");
        exec = Fn<ExecFn>("pawnio_execute"); fechar = Fn<CloseFn>("pawnio_close");
        Chk(abrir(out h));
        byte[] blob = File.ReadAllBytes(modulo);
        Chk(carregar(h, blob, new UIntPtr((uint)blob.Length)));
    }

    T Fn<T>(string nome) where T : class {
        IntPtr f = GetProcAddress(lib, nome);
        if (f == IntPtr.Zero) throw new EcException("PawnIO sem " + nome);
        return (T)(object)Marshal.GetDelegateForFunctionPointer(f, typeof(T));
    }

    static void Chk(int hr) { if (hr != 0) throw new EcException("PawnIO erro 0x" + hr.ToString("X8")); }
    static void Porta(byte p) { if (p != 0x62 && p != 0x66) throw new ArgumentException("porta fora da lista"); }

    public byte Ler(byte porta) {
        Porta(porta);
        ulong[] saida = new ulong[1];
        UIntPtr n;
        Chk(exec(h, "ioctl_pio_read", new ulong[] { porta }, new UIntPtr(1u), saida, new UIntPtr(1u), out n));
        return (byte)saida[0];
    }

    public void Escrever(byte porta, byte valor) {
        Porta(porta);
        UIntPtr n;
        Chk(exec(h, "ioctl_pio_write", new ulong[] { porta, valor }, new UIntPtr(2u), null, UIntPtr.Zero, out n));
    }

    public void Dispose() {
        if (h != IntPtr.Zero) fechar(h);
        h = IntPtr.Zero;
        if (lib != IntPtr.Zero) FreeLibrary(lib);
        lib = IntPtr.Zero;
    }
}

// EC simulado com o mesmo protocolo 0x62/0x66 (so para o autoteste).
class EcSimulado : IPortas {
    public readonly byte[] Regs = new byte[256];
    public bool Travado;
    byte cmd, dados, addr;
    int fase;
    bool obf;

    public byte Ler(byte porta) {
        if (porta == 0x66) return (byte)((obf ? 1 : 0) | (Travado ? 2 : 0));
        obf = false;
        return dados;
    }

    public void Escrever(byte porta, byte valor) {
        if (porta == 0x66) { cmd = valor; fase = 0; return; }
        if (cmd == 0x80) { dados = Regs[valor]; obf = true; return; }
        if (fase == 0) { addr = valor; fase = 1; }
        else { Regs[addr] = valor; fase = 0; }
    }
}

class ThinkPad {
    const int ALTA_RPM = 4000; // teste: "ja estava alta" se passar disso antes do maximo (chute, ajustar)
    static readonly string Pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VisualMac");
    static readonly string OkPath = Path.Combine(Pasta, "thinkpad-ok.txt");
    static readonly string LogPath = Path.Combine(Pasta, "thinkpad.log");
    static readonly string DllPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PawnIO", "PawnIOLib.dll");
    static readonly string ModuloPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LpcACPIEC.bin");
    static readonly object Trava = new object();
    static readonly Regex ModeloRegex = new Regex(@"^(T(60|61|400|410|420|430|440|500|510|520|530|540)(si|s|i|p)?|W(500|510|520|530|540|700|701)|X(60|61|200|201|220|230|240)(s|i|t| Tablet)?|R(60|61|400|500)|L(410|412|420|430|510|512|520|530))$");
    static PawnPortas driver;
    static Ec ec;
    static volatile bool parado;

    static int Main(string[] a) {
        try {
            switch (a.Length > 0 ? a[0] : "") {
                case "": return Executa();
                case "verificar": return Verifica();
                case "teste": return Teste();
                case "autoteste": return AutoTeste();
                case "--sair": return Sair();
                default: Console.WriteLine("uso: ThinkPad.exe [verificar | teste | autoteste | --sair]"); return 1;
            }
        } catch (EcException x) {
            Console.WriteLine("erro: " + x.Message);
            return 3;
        } finally {
            // ProcessExit chama Solta depois do Main: com ec nulo ele nao toca na DLL ja liberada
            lock (Trava) { ec = null; if (driver != null) driver.Dispose(); }
        }
    }

    static int Verifica() {
        Console.WriteLine("Experimental: nunca foi testado em um ThinkPad de verdade.");
        string fab = Registro("SystemManufacturer"), ver = Registro("SystemVersion");
        bool aceito = Aceito(fab, ver);
        Console.WriteLine("Modelo: " + ver + " | aceito: " + (aceito ? "sim" : "nao"));
        if (!aceito) return 1;
        bool arquivos = File.Exists(DllPath) && File.Exists(ModuloPath);
        Console.WriteLine("PawnIO e modulo: " + (arquivos ? "existem" : "nao encontrados"));
        if (!arquivos) return 2;
        try {
            driver = new PawnPortas(DllPath, ModuloPath);
            ec = new Ec(driver, new Mutex(false, @"Global\Access_EC"));
        } catch (Exception x) { Console.WriteLine("driver: " + x.Message); return 2; }
        Leitura l = LerTudo(ec);
        Console.WriteLine(string.Format("0x2F={0:X2}  RPM={1}  CPU={2} C", l.Ctrl, l.Rpm, l.Temp));
        if (!Plausivel(l)) { Console.WriteLine("leitura implausivel, nao vou escrever"); return 3; }
        Console.WriteLine("Pronto.");
        return 0;
    }

    static int Teste() {
        int c = Verifica();
        if (c != 0) return c;
        Console.WriteLine("Teste: 8 s no maximo, depois volta ao automatico.");
        int antes = LerTudo(ec).Rpm, durante = 0;
        byte ctrl;
        SetConsoleCtrlHandler(AoFechar, true);
        try { ec.Escreve(0x07); Thread.Sleep(8000); durante = LerTudo(ec).Rpm; }
        finally { Solta("fim do teste"); }
        ctrl = LerTudo(ec).Ctrl;
        if (ctrl != 0x80) { Console.WriteLine("ATENCAO: nao voltou ao automatico (0x2F={0:X2}).", ctrl); return 3; }
        if (antes == 65535 || durante == 65535) { Console.WriteLine("Sem leitura de rotacao. Nao gravei o ok."); return 1; }
        bool subiu = Subiu(antes, durante);
        Console.WriteLine("RPM antes {0}, no maximo {1}: {2}", antes, durante, subiu ? "subiu" : "nao subiu");
        if (!subiu && Math.Min(antes, durante) < ALTA_RPM) { Console.WriteLine("Nao gravei o ok."); return 1; }
        Directory.CreateDirectory(Pasta);
        File.WriteAllText(OkPath, Registro("SystemVersion"));
        Console.WriteLine("Gravado: " + OkPath);
        return 0;
    }

    static int Executa() {
        bool novo;
        var instancia = new Mutex(true, @"Local\VisualMacThinkPad", out novo);
        if (!novo) { Console.WriteLine("ja esta rodando."); return 0; }
        try {
            if (!File.Exists(OkPath) || File.ReadAllText(OkPath).Trim() != Registro("SystemVersion")) {
                Console.WriteLine("Rode 'ThinkPad.exe teste' antes (modelo ainda nao testado).");
                return 1;
            }
            int c = Verifica();
            if (c != 0) return c;
            var sair = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\VisualMacThinkPadSair");
            SystemEvents.PowerModeChanged += (s, e) => { if (e.Mode == PowerModes.Suspend) Solta("suspendeu"); else if (e.Mode == PowerModes.Resume) parado = false; };
            // SessionEnding pode ser cancelado (deixaria parado para sempre); SessionEnded so vem no desligamento de verdade
            SystemEvents.SessionEnded += (s, e) => Solta("fim de sessao");
            AppDomain.CurrentDomain.ProcessExit += (s, e) => Solta("saiu");
            SetConsoleCtrlHandler(AoFechar, true);
            Log("iniciado");
            Console.WriteLine("Rodando. Para sair: ThinkPad.exe --sair");
            var ctl = new Controle();
            try {
                while (!sair.WaitOne(3000)) {
                    bool ok = false; int temp = 0;
                    try {
                        Leitura l = LerTudo(ec);
                        ok = Plausivel(l); temp = l.Temp;
                        if (!ok) Log("leitura implausivel");
                    } catch (EcException x) { Log("leitura: " + x.Message); }
                    byte v = ctl.Passo(ok, temp);
                    try { lock (Trava) { if (!parado) ec.Escreve(v); } if (ok) ctl.Certo(); }
                    catch (EcException x) { Log("escrita: " + x.Message); if (ok) ctl.Falhas++; }
                    if (ctl.Desistir) { Log("3 falhas seguidas; encerrando"); break; }
                }
            } finally { Solta("encerrou"); }
            return 0;
        } finally { instancia.ReleaseMutex(); }
    }

    static int Sair() {
        try {
            EventWaitHandle.OpenExisting(@"Local\VisualMacThinkPadSair").Set();
            Console.WriteLine("Pedido de saida enviado.");
            return 0;
        } catch (WaitHandleCannotBeOpenedException) {
            Console.WriteLine("Nao esta rodando.");
            return 1;
        }
    }

    // Ctrl+C e fechar a janela no X tambem devolvem o automatico. Em campo estatico para o coletor nao levar.
    delegate bool FechouFn(uint tipo);
    [DllImport("kernel32")] static extern bool SetConsoleCtrlHandler(FechouFn f, bool por);
    static readonly FechouFn AoFechar = t => { Solta("janela fechada"); return false; };

    // Volta o EC ao automatico (0x80). Chamado em todas as saidas.
    static void Solta(string motivo) {
        lock (Trava) {
            parado = true; // o laco nao religa enquanto suspende ou encerra
            if (ec == null) return;
            for (int i = 0; i < 3; i++)
                try { ec.Escreve(0x80); Log("automatico: " + motivo); return; }
                catch (Exception x) { Log("falha ao soltar (" + motivo + "): " + x.Message); }
        }
    }

    static void Log(string msg) {
        try {
            Directory.CreateDirectory(Pasta);
            if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 65536) File.Delete(LogPath);
            File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + msg + Environment.NewLine);
        } catch (Exception) { }
    }

    static string Registro(string nome) {
        using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS")) {
            return k == null ? null : k.GetValue(nome) as string;
        }
    }

    static Leitura LerTudo(Ec e) {
        return new Leitura {
            Ctrl = e.Ler(0x2F),
            Rpm = e.Ler(0x84) | (e.Ler(0x85) << 8),
            Temp = e.Ler(0x78)
        };
    }

    // 0x2F so com bits validos (0x38 zerado); temperatura 15-110; RPM <= 8000 (ou 65535 = sem leitura).
    static bool Plausivel(Leitura l) {
        return (l.Ctrl & 0x38) == 0 && l.Temp >= 15 && l.Temp <= 110 && (l.Rpm <= 8000 || l.Rpm == 65535);
    }

    static bool Subiu(int antes, int durante) { return durante >= antes + 300; } // menos que isso e oscilacao normal

    static bool Aceito(string fab, string ver) {
        if (fab == null || ver == null || fab.ToUpperInvariant().IndexOf("LENOVO") < 0) return false;
        return ver.StartsWith("ThinkPad ") && ModeloRegex.IsMatch(ver.Substring(9).Trim());
    }

    static bool Lanca<T>(Action a) where T : Exception {
        try { a(); return false; }
        catch (Exception e) { return e is T; }
    }

    static int AutoTeste() {
        int f = 0;
        Action<bool, string> chk = (cond, nome) => { if (!cond) { f++; Console.WriteLine("FALHOU: " + nome); } };
        var cq = new Controle();
        chk(cq.Passo(true, 79) == 0x07 && cq.Passo(true, 80) == 0x80 && cq.Passo(true, 76) == 0x80 && cq.Passo(true, 74) == 0x07, "muito quente devolve ao firmware");

        var sim = new EcSimulado();
        var ec = new Ec(sim, new Mutex(false));
        sim.Regs[0x2F] = 0x80; sim.Regs[0x78] = 60; sim.Regs[0x84] = 0x20; sim.Regs[0x85] = 0x0B;
        chk(ec.Ler(0x78) == 60, "leitura de 0x78");
        chk(ec.Ler(0x2F) == 0x80, "leitura de 0x2F");
        ec.Escreve(0x07); chk(sim.Regs[0x2F] == 0x07, "escrita 0x07");
        ec.Escreve(0x80); chk(sim.Regs[0x2F] == 0x80, "escrita 0x80");
        sim.Travado = true;
        chk(Lanca<EcException>(() => ec.Ler(0x78)), "timeout na leitura");
        chk(Lanca<EcException>(() => ec.Escreve(0x07)), "timeout na escrita");
        sim.Travado = false;
        chk(Lanca<ArgumentException>(() => ec.Escreve(0x00)), "recusa 0x00");
        chk(Lanca<ArgumentException>(() => ec.Escreve(0x40)), "recusa 0x40");

        var c = new Controle();
        chk(c.Passo(true, 70) == 0x07, "liga em 70");
        chk(c.Passo(true, 60) == 0x07, "histerese: 60 continua quente");
        chk(c.Passo(true, 57) == 0x80, "solta em 57");
        chk(c.Passo(true, 60) == 0x80, "nao reaquece em 60");
        chk(c.Passo(true, 65) == 0x07, "reaquece em 65");
        c = new Controle();
        c.Passo(true, 70); c.Passo(false, 0); c.Passo(false, 0);
        chk(c.Passo(false, 0) == 0x80 && c.Desistir, "3 falhas seguidas voltam a 0x80 e encerram");
        c.Passo(true, 70); chk(c.Desistir, "leitura boa sem escrita boa nao zera");
        c.Certo(); chk(c.Passo(true, 70) == 0x07 && !c.Desistir, "volta completa zera as falhas");
        chk(Subiu(2800, 4200) && !Subiu(2800, 2850) && !Subiu(0, 0), "rotacao subiu");

        chk(Aceito("LENOVO", "ThinkPad T430"), "aceita T430");
        chk(Aceito("LENOVO", "ThinkPad X230 Tablet"), "aceita X230 Tablet");
        chk(Aceito("LENOVO", "ThinkPad T420s"), "aceita T420s");
        chk(!Aceito("LENOVO", "ThinkPad L440"), "recusa L440");
        chk(!Aceito("LENOVO", "ThinkPad T450"), "recusa T450");
        chk(!Aceito("LENOVO", "ThinkPad X1 Carbon"), "recusa X1 Carbon");
        chk(!Aceito("LENOVO", "Lenovo IdeaPad S145-15IIL"), "recusa IdeaPad");
        chk(!Aceito("HP", "ThinkPad T430"), "recusa fabricante HP");

        chk(Plausivel(new Leitura { Ctrl = 0x80, Rpm = 2800, Temp = 50 }), "leitura normal e plausivel");
        chk(!Plausivel(new Leitura { Ctrl = 0x10, Rpm = 2800, Temp = 50 }), "0x2F invalido e implausivel");
        chk(!Plausivel(new Leitura { Ctrl = 0x80, Rpm = 2800, Temp = 0 }), "temperatura 0 e implausivel");
        chk(!Plausivel(new Leitura { Ctrl = 0x80, Rpm = 9000, Temp = 50 }), "RPM 9000 e implausivel");
        chk(Plausivel(new Leitura { Ctrl = 0x80, Rpm = 65535, Temp = 50 }), "RPM 65535 e aceito");

        Console.WriteLine(f == 0 ? "autoteste OK" : "autoteste: " + f + " falha(s)");
        return f;
    }
}
