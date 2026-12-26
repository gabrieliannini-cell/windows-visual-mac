// Gestos de quatro dedos no estilo do Mac para touchpads ELAN antigos (os que NAO sao "de precisao").
// Le os pacotes brutos do touchpad (formato 0x5D, o mesmo do driver elan_i2c do Linux). Nao muda o registro nem o driver.
// Gestos.exe            inicia (uma instancia)        Gestos.exe --sair    encerra
// Gestos.exe --teste [gravacao]   testa a logica; com gravacao, mostra os gestos achados nela
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Reflection;
using System.Runtime.InteropServices; using System.Text; using System.Threading; using System.Windows.Forms;

enum G { Nada, Cima, Baixo, Esquerda, Direita, Juntar, Separar }

// Um gesto por toque: dispara uma vez e so rearma quando restam dois dedos ou menos.
class Leitor
{
    const double Passo = 350, Junta = .88, Separa = 1.15, Pinca = .13;   // sensibilidade: distancia, razao da abertura e quanto ela muda por distancia andada
    int n; double x0, y0, a0; bool feito;
    public int Dedos;
    public G Pacote(byte[] b, int o)
    {
        if (b.Length < o + 27 || b[o] != 0x5D) return G.Nada;
        double[] x = new double[5], y = new double[5]; int k = 0;
        for (int i = 0, p = o + 2; i < 5; i++)
            if ((b[o + 1] >> (3 + i) & 1) == 1) { x[k] = (b[p] & 0xF0) << 4 | b[p + 1]; y[k++] = (b[p] & 0x0F) << 8 | b[p + 2]; p += 5; }
        return Quadro(x, y, k);
    }
    public G Quadro(double[] x, double[] y, int k)
    {
        Dedos = k;
        if (k <= 2) feito = false;
        if (k < 4) { n = k; return G.Nada; }
        double cx = 0, cy = 0, a = 0;
        for (int i = 0; i < k; i++) { cx += x[i] / k; cy += y[i] / k; }
        for (int i = 0; i < k; i++) a += Math.Sqrt((x[i] - cx) * (x[i] - cx) + (y[i] - cy) * (y[i] - cy)) / k;
        if (k != n) { n = k; x0 = cx; y0 = cy; a0 = a; return G.Nada; }
        if (feito) return G.Nada;
        double dx = cx - x0, dy = cy - y0, ax = Math.Abs(dx), ay = Math.Abs(dy), r = a / Math.Max(a0, 1);
        G g = G.Nada;
        bool pinca = Math.Abs(a - a0) > Pinca * Math.Sqrt(dx * dx + dy * dy);   // medido: deslizar fica ate .10, juntar/separar a partir de .16
        if (pinca) { if (r < Junta) g = G.Juntar; else if (r > Separa) g = G.Separar; }
        else if (ay > Passo && ay > 1.5 * ax) g = dy > 0 ? G.Cima : G.Baixo;   // no touchpad, y cresce para cima
        else if (ax > Passo && ax > 1.5 * ay) g = dx > 0 ? G.Direita : G.Esquerda;
        feito = g != G.Nada;
        return g;
    }
}

class Gestos : Form
{
    [StructLayout(LayoutKind.Sequential)] struct RID { public ushort p, u; public uint f; public IntPtr h; }
    [StructLayout(LayoutKind.Sequential)] struct RDL { public IntPtr h; public uint t; }
    [StructLayout(LayoutKind.Sequential)] struct KBH { public uint vk, sc, fl, t; public UIntPtr x; }
    [StructLayout(LayoutKind.Sequential)] struct MI { public int x, y; public uint d, f, t; public UIntPtr e; }
    [StructLayout(LayoutKind.Sequential)] struct KI { public ushort vk, sc; public uint f, t; public UIntPtr e; }
    [StructLayout(LayoutKind.Explicit)] struct U { [FieldOffset(0)] public MI m; [FieldOffset(0)] public KI k; }
    [StructLayout(LayoutKind.Sequential)] struct INP { public uint t; public U u; }
    delegate IntPtr HP(int c, IntPtr w, IntPtr l);
    [DllImport("user32", SetLastError = true)] static extern bool RegisterRawInputDevices(RID[] d, uint n, uint s);
    [DllImport("user32")] static extern uint GetRawInputData(IntPtr h, uint c, byte[] b, ref uint s, uint hs);
    [DllImport("user32")] static extern uint GetRawInputDeviceList([Out] RDL[] l, ref uint n, uint s);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern uint GetRawInputDeviceInfoW(IntPtr h, uint c, StringBuilder d, ref uint s);
    [DllImport("user32", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HP f, IntPtr m, uint t);
    [DllImport("user32")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("user32", SetLastError = true)] static extern uint SendInput(uint n, INP[] i, int s);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);

    const string Nome = "VisualMac.Gestos"; static readonly UIntPtr Meu = new UIntPtr(0x47455354);
    readonly Leitor leitor = new Leitor(); readonly Dictionary<IntPtr, bool> elan = new Dictionary<IntPtr, bool>();
    int ultimo4 = Environment.TickCount - 100000; readonly HashSet<uint> presas = new HashSet<uint>(); HP hp; IntPtr hook;

    static string NomeDe(IntPtr h) { uint n = 512; StringBuilder s = new StringBuilder(512); GetRawInputDeviceInfoW(h, 0x20000007, s, ref n); return s.ToString(); }
    static bool EhElan(IntPtr h) { return NomeDe(h).IndexOf("HID#ELAN", StringComparison.OrdinalIgnoreCase) >= 0; }
    static bool TemElan()
    {
        uint n = 0, z = (uint)Marshal.SizeOf(typeof(RDL)); GetRawInputDeviceList(null, ref n, z); RDL[] l = new RDL[n]; GetRawInputDeviceList(l, ref n, z);
        foreach (RDL d in l) if (d.t == 2 && EhElan(d.h)) return true;
        return false;
    }
    protected override void SetVisibleCore(bool v) { base.SetVisibleCore(false); }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!RegisterRawInputDevices(new RID[] { new RID { p = 0xFF00, u = 1, f = 0x100 /*em segundo plano*/, h = Handle } }, 1, (uint)Marshal.SizeOf(typeof(RID)))) throw new System.ComponentModel.Win32Exception();
        hp = Teclas; hook = SetWindowsHookEx(13, hp, GetModuleHandle(null), 0);
    }
    protected override void OnFormClosed(FormClosedEventArgs e) { UnhookWindowsHookEx(hook); base.OnFormClosed(e); }

    // Com quatro dedos no touchpad (e ate 0,4 s depois, porque o driver as vezes atrasa), segura os atalhos que o driver da ELAN injeta. Tecla digitada (sem a marca de injetada) sempre passa.
    IntPtr Teclas(int c, IntPtr w, IntPtr l)
    {
        if (c >= 0)
        {
            KBH k = (KBH)Marshal.PtrToStructure(l, typeof(KBH));
            if ((k.fl & 0x10) != 0 && k.x != Meu)
            {
                if ((k.fl & 0x80) != 0) { if (presas.Remove(k.vk)) return (IntPtr)1; }
                else if (leitor.Dedos >= 4 || unchecked(Environment.TickCount - ultimo4) < 400) { presas.Add(k.vk); return (IntPtr)1; }
            }
        }
        return CallNextHookEx(hook, c, w, l);
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0xFF)
        {
            uint hs = (uint)(8 + 2 * IntPtr.Size), n = 0; GetRawInputData(m.LParam, 0x10000003, null, ref n, hs);
            byte[] b = new byte[n]; GetRawInputData(m.LParam, 0x10000003, b, ref n, hs);
            IntPtr d = IntPtr.Size == 8 ? (IntPtr)BitConverter.ToInt64(b, 8) : (IntPtr)BitConverter.ToInt32(b, 8); bool ok;
            if (!elan.TryGetValue(d, out ok)) elan[d] = ok = EhElan(d);
            int o = (int)hs + 8;   // RAWHID: tamanho e quantidade (4 bytes cada) antes dos dados
            if (ok) { G g = leitor.Pacote(b, o); if (leitor.Dedos >= 4) ultimo4 = Environment.TickCount; if (g != G.Nada) Faz(g); }
        }
        base.WndProc(ref m);
    }
    static void Combo(params ushort[] v)
    {
        INP[] i = new INP[v.Length * 2];
        for (int k = 0; k < i.Length; k++)
        {
            bool solta = k >= v.Length; ushort t = v[solta ? i.Length - 1 - k : k];
            i[k].t = 1; i[k].u.k = new KI { vk = t, f = (solta ? 2u : 0) | (t == 0x5B || t >= 0x25 && t <= 0x28 ? 1u : 0), e = Meu };
        }
        SendInput((uint)i.Length, i, Marshal.SizeOf(typeof(INP)));
    }
    static bool VisaoAberta()
    {
        StringBuilder s = new StringBuilder(128); GetClassName(GetForegroundWindow(), s, 128); string c = s.ToString();
        return c == "XamlExplorerHostIslandWindow" || c == "MultitaskingViewFrame";
    }
    static void Faz(G g)
    {
        switch (g)
        {
            case G.Cima: if (!VisaoAberta()) Combo(0x5B, 0x09); break;                              // Mission Control: Win+Tab
            case G.Baixo: if (VisaoAberta()) Combo(0x1B); else Combo(0x11, 0x12, 0x09); break;      // fecha a visao, ou mostra as janelas: Ctrl+Alt+Tab
            case G.Esquerda: Combo(0x11, 0x5B, 0x27); break;                                         // proxima area de trabalho
            case G.Direita: Combo(0x11, 0x5B, 0x25); break;                                          // area anterior
            case G.Juntar: Combo(0x11, 0x1B); break;                                                 // Launchpad: menu Iniciar (Ctrl+Esc)
            case G.Separar:                                                                          // mostra a area de trabalho; repetir traz as janelas de volta
                Thread t = new Thread(delegate () { try { Type s = Type.GetTypeFromProgID("Shell.Application"); s.InvokeMember("ToggleDesktop", BindingFlags.InvokeMethod, null, Activator.CreateInstance(s), null); } catch (Exception) { } });
                t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start(); break;
        }
    }

    static List<G> Simula(int dedos, double dx, double dy, double r)
    {
        Leitor l = new Leitor(); List<G> s = new List<G>();
        for (int q = 0; q <= 30; q++)
        {
            double f = q / 30.0; double[] x = new double[5], y = new double[5];
            for (int i = 0; i < dedos; i++) { double e = 1 + (r - 1) * f; x[i] = 1500 + dx * f + 600 * e * Math.Cos(i * 1.6); y[i] = 1000 + dy * f + 600 * e * Math.Sin(i * 1.6); }
            G g = l.Quadro(x, y, dedos); if (g != G.Nada) s.Add(g);
        }
        return s;
    }
    static int Teste(string arq)
    {
        int erros = 0; Action<string, bool> v = delegate (string t, bool ok) { Console.WriteLine((ok ? "ok    " : "FALHA ") + t); if (!ok) erros++; };
        Func<int, double, double, double, G, bool> um = delegate (int n, double dx, double dy, double r, G g) { List<G> s = Simula(n, dx, dy, r); return g == G.Nada ? s.Count == 0 : s.Count == 1 && s[0] == g; };
        v("quatro dedos para cima", um(4, 50, 1200, 1, G.Cima)); v("quatro dedos para baixo", um(4, -50, -1200, 1, G.Baixo));
        v("quatro dedos para a esquerda", um(4, -1500, 100, 1, G.Esquerda)); v("quatro dedos para a direita", um(4, 1500, 100, 1, G.Direita));
        v("juntar", um(4, 80, 60, .6, G.Juntar)); v("separar", um(4, 80, 60, 1.6, G.Separar)); v("juntar andando para o lado", um(4, 1200, 0, .68, G.Juntar)); v("cinco dedos tambem valem", um(5, 0, 1200, 1, G.Cima));
        v("tres dedos ficam com o driver", um(3, 0, 1500, 1, G.Nada)); v("dois dedos (rolagem) nao disparam", um(2, 0, 1500, 1, G.Nada));
        v("quatro dedos parados nao disparam", um(4, 60, 60, 1.05, G.Nada)); v("diagonal nao dispara", um(4, 900, 900, 1, G.Nada));
        byte[] p = new byte[32]; p[0] = 0x5D; p[1] = 0x08; p[2] = 0x34; p[3] = 0x23; p[4] = 0x2E; Leitor l = new Leitor(); l.Pacote(p, 0);
        v("pacote com um dedo", l.Dedos == 1); v("pacote curto e ignorado", new Leitor().Pacote(new byte[4], 0) == G.Nada);
        v("tamanho de INPUT", Marshal.SizeOf(typeof(INP)) == (IntPtr.Size == 8 ? 40 : 28));
        if (arq != null)
        {
            Leitor r = new Leitor();
            foreach (string s in File.ReadAllLines(arq))
                if (s.StartsWith("ETAPA")) Console.Write("\n" + s + ": ");
                else if (s.StartsWith("pacote ")) { G g = r.Pacote(Array.ConvertAll(s.Substring(7).Split('-'), delegate (string h) { return byte.Parse(h, NumberStyles.HexNumber); }), 8); if (g != G.Nada) Console.Write(g + " "); }
            Console.WriteLine();
        }
        return erros;
    }
    [STAThread] static int Main(string[] a)
    {
        if (a.Length > 0 && a[0] == "--teste") return Teste(a.Length > 1 ? a[1] : null);
        bool nova; EventWaitHandle sair = new EventWaitHandle(false, EventResetMode.AutoReset, Nome, out nova);
        if (a.Length > 0 && a[0] == "--sair") { if (nova) return 1; sair.Set(); return 0; }
        if (!nova) return 0;
        if (!TemElan()) { MessageBox.Show("Este programa so funciona em touchpads ELAN antigos.\n\nSe o seu e \"de precisao\", use Configuracoes > Bluetooth e dispositivos > Touchpad.", "Gestos"); return 2; }
        Gestos f = new Gestos(); IntPtr h = f.Handle;
        ThreadPool.RegisterWaitForSingleObject(sair, delegate { f.BeginInvoke((Action)delegate { f.Close(); Application.Exit(); }); }, null, -1, true);
        Application.Run(); GC.KeepAlive(sair); return 0;
    }
}
