// Ekran Sesi (Windows): ses çalan bir programın penceresi 4K ekrandaysa
// o programın sesini 4K monitörün hoparlörüne yönlendirir, değilse varsayılana döndürür.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace EkranSesi
{
    class Ayarlar
    {
        public string Hoparlor = "M70D";
        public string AktifHoparlor = "Hoparlör (Realtek";
        public int MinGenislik = 3400;
        public HashSet<string> Haric = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "chrome", "firefox", "msedge", "audiodg" };

        public static Ayarlar Yukle(string klasor)
        {
            var a = new Ayarlar();
            string yol = Path.Combine(klasor, "ayarlar.txt");
            if (!File.Exists(yol)) return a;
            foreach (var satir in File.ReadAllLines(yol))
            {
                var s = satir.Trim();
                if (s.Length == 0 || s.StartsWith("#")) continue;
                int i = s.IndexOf('=');
                if (i < 0) continue;
                string k = s.Substring(0, i).Trim().ToLowerInvariant(), v = s.Substring(i + 1).Trim();
                if (k == "hoparlor") a.Hoparlor = v;
                else if (k == "aktif_hoparlor") a.AktifHoparlor = v;
                else if (k == "min_genislik") int.TryParse(v, out a.MinGenislik);
                else if (k == "haric")
                {
                    a.Haric.Clear();
                    foreach (var p in v.Split(',')) if (p.Trim().Length > 0) a.Haric.Add(p.Trim().Replace(".exe", ""));
                }
            }
            return a;
        }
    }

    class Yonlendirici
    {
        readonly Ayarlar ayar;
        readonly Action<string> log;
        readonly Action<bool> durumDegisti;
        bool? oncekiAktif = null;
        // pid -> şu an 4K hoparlöre yönlendirilmiş mi
        readonly Dictionary<uint, bool> durum = new Dictionary<uint, bool>();

        public Yonlendirici(Ayarlar a, Action<string> l, Action<bool> d = null) { ayar = a; log = l; durumDegisti = d; }

        public void Tur(bool sadeceGoster)
        {
            var varsayilan = Ses.VarsayilanCikis();
            bool aktif = string.IsNullOrEmpty(ayar.AktifHoparlor) ||
                (varsayilan != null && varsayilan.Ad.IndexOf(ayar.AktifHoparlor, StringComparison.OrdinalIgnoreCase) >= 0);

            if (sadeceGoster)
            {
                log("Varsayılan çıkış: " + (varsayilan != null ? varsayilan.Ad : "(yok)") +
                    (aktif ? "  ==> AKTİF" : "  ==> PASİF (yönlendirme kapalı)"));
            }
            else
            {
                if (oncekiAktif != aktif)
                {
                    oncekiAktif = aktif;
                    if (durumDegisti != null) durumDegisti(aktif);
                    log(aktif
                        ? ("Aktif (varsayılan çıkış: " + (varsayilan != null ? varsayilan.Ad : "?") + ")")
                        : ("Pasif (varsayılan çıkış: " + (varsayilan != null ? varsayilan.Ad : "yok") + ")"));
                }
                if (!aktif)
                {
                    if (durum.Count > 0) HepsiniGeriAl();
                    return;
                }
            }

            var hedefMonitorler = Ekran.HedefMonitorler(ayar.MinGenislik);
            var cihazlar = Ses.CikisCihazlari();
            var hedef = cihazlar.FirstOrDefault(c => c.Ad.IndexOf(ayar.Hoparlor, StringComparison.OrdinalIgnoreCase) >= 0);
            if (sadeceGoster)
            {
                log("4K ekran sayısı: " + hedefMonitorler.Count);
                foreach (var c in cihazlar) log("Hoparlör: " + c.Ad + (c == hedef ? "   <== 4K hoparlör" : ""));
            }
            if (hedef == null) { if (sadeceGoster) log("4K hoparlör bulunamadı!"); return; }

            var canli = new HashSet<uint>();
            foreach (uint pid in Ses.SesCalanProgramlar(sadeceGoster ? log : null))
            {
                canli.Add(pid);
                string ad = ProgramAdi(pid);
                if (sadeceGoster) log(string.Format("Ses oturumu: {0} (pid {1})", ad ?? "?", pid));
                if (ad == null || ayar.Haric.Contains(ad)) continue;
                IntPtr pencere = PencereBul(pid, ad);
                if (sadeceGoster && pencere == IntPtr.Zero) log("  -> penceresi bulunamadı");
                if (pencere == IntPtr.Zero || Win.IsIconic(pencere)) continue;

                bool dortKte = hedefMonitorler.Contains(Win.MonitorFromWindow(pencere, 2));
                if (sadeceGoster) { log(string.Format("Ses çalan: {0} (pid {1}) -> {2}", ad, pid, dortKte ? "4K ekranda" : "diğer ekranda")); continue; }

                bool eski;
                if (durum.TryGetValue(pid, out eski))
                {
                    if (eski == dortKte) continue;
                }
                else if (!dortKte)
                {
                    // İlk kez görüldü ve 4K'da değil: önceki çalışmadan kalma 4K ayarı varsa temizle,
                    // kullanıcının kendi elle yaptığı ayara dokunma.
                    durum[pid] = false;
                    string mevcut = Politika.Al(pid);
                    if (mevcut == null || mevcut.IndexOf(hedef.Id, StringComparison.OrdinalIgnoreCase) < 0) continue;
                }

                Politika.Ayarla(pid, dortKte ? hedef.Id : null);
                durum[pid] = dortKte;
                log(ad + (dortKte ? " -> 4K hoparlör" : " -> normal hoparlör"));
            }
            foreach (var pid in durum.Keys.Where(p => !canli.Contains(p) && !CalisiyorMu(p)).ToList()) durum.Remove(pid);
        }

        // Kapanırken bizim 4K'ya yönlendirdiğimiz programları normale döndür.
        public void HepsiniGeriAl()
        {
            foreach (var kv in durum.Where(k => k.Value).ToList())
            {
                try { Politika.Ayarla(kv.Key, null); } catch { }
            }
            durum.Clear();
        }

        static bool CalisiyorMu(uint pid)
        {
            try { using (var p = Process.GetProcessById((int)pid)) return !p.HasExited; } catch { return false; }
        }

        static string ProgramAdi(uint pid)
        {
            if (pid == 0) return null;
            try { using (var p = Process.GetProcessById((int)pid)) return p.ProcessName; } catch { return null; }
        }

        // Programın görünür en büyük penceresini bulur. Sesi çalan işlemin penceresi yoksa
        // (Spotify, Discord gibi) aynı adlı işlemlerin pencerelerine bakar. Store uygulamalarında
        // pencere çerçevesi ApplicationFrameHost'a ait olduğundan çerçevenin içine de bakılır.
        static IntPtr PencereBul(uint pid, string ad)
        {
            IntPtr w = Pencere.EnBuyuk(new HashSet<uint> { pid });
            if (w != IntPtr.Zero) return w;
            var ayniAd = new HashSet<uint>();
            foreach (var p in Process.GetProcessesByName(ad)) using (p) ayniAd.Add((uint)p.Id);
            return Pencere.EnBuyuk(ayniAd);
        }
    }

    static class Program
    {
        static string klasor = AppDomain.CurrentDomain.BaseDirectory;
        static string logYolu = Path.Combine(klasor, "ekran-sesi.log");

        static void Log(string m)
        {
            try
            {
                var fi = new FileInfo(logYolu);
                if (fi.Exists && fi.Length > 1000000) fi.Delete();
                File.AppendAllText(logYolu, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + m + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }

        [STAThread]
        static int Main(string[] args)
        {
            var ayar = Ayarlar.Yukle(klasor);

            if (args.Contains("--test"))
            {
                Console.OutputEncoding = Encoding.UTF8;
                new Yonlendirici(ayar, Console.WriteLine).Tur(true);
                Console.WriteLine("Politika testi: " + Politika.KendiniTest(Ses.CikisCihazlari()));
                return 0;
            }

            bool yeni;
            using (var tek = new Mutex(true, "EkranSesi_TekKopya", out yeni))
            {
                if (!yeni) return 0;
                Application.EnableVisualStyles();
                var simge = new NotifyIcon { Icon = SystemIcons.Application, Text = "Ekran Sesi", Visible = true };
                var y = new Yonlendirici(ayar, Log, aktif => { simge.Text = aktif ? "Ekran Sesi (Aktif)" : "Ekran Sesi (Pasif)"; });
                Log("Başladı. Hedef: " + ayar.Hoparlor + ", Aktif çıkış: " + ayar.AktifHoparlor);

                var menu = new ContextMenuStrip();
                menu.Items.Add("Günlüğü aç", null, (s, e) => { try { Process.Start("notepad.exe", "\"" + logYolu + "\""); } catch { } });
                menu.Items.Add("Çıkış", null, (s, e) => Application.Exit());
                simge.ContextMenuStrip = menu;

                var zamanlayici = new System.Windows.Forms.Timer { Interval = 1000 };
                zamanlayici.Tick += (s, e) =>
                {
                    try { y.Tur(false); } catch (Exception ex) { Log("Hata: " + ex.Message); }
                };
                zamanlayici.Start();

                Application.ApplicationExit += (s, e) => { y.HepsiniGeriAl(); simge.Visible = false; Log("Kapandı."); };
                Microsoft.Win32.SystemEvents.SessionEnding += (s, e) => y.HepsiniGeriAl();
                Application.Run();
            }
            return 0;
        }
    }

    // ---------- Ekranlar ----------
    static class Ekran
    {
        public static HashSet<IntPtr> HedefMonitorler(int minGenislik)
        {
            var sonuc = new HashSet<IntPtr>();
            Win.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr h, IntPtr dc, ref Win.RECT r, IntPtr d) =>
            {
                var mi = new Win.MONITORINFOEX();
                mi.cbSize = Marshal.SizeOf(typeof(Win.MONITORINFOEX));
                if (Win.GetMonitorInfo(h, ref mi))
                {
                    var dm = new Win.DEVMODE();
                    dm.dmSize = (short)Marshal.SizeOf(typeof(Win.DEVMODE));
                    if (Win.EnumDisplaySettings(mi.szDevice, -1, ref dm) && dm.dmPelsWidth >= minGenislik) sonuc.Add(h);
                }
                return true;
            }, IntPtr.Zero);
            return sonuc;
        }
    }

    static class Pencere
    {
        public static IntPtr EnBuyuk(HashSet<uint> pidler)
        {
            IntPtr enIyi = IntPtr.Zero; long enIyiAlan = 0;
            Win.EnumWindows((w, l) =>
            {
                if (!Win.IsWindowVisible(w) || Gizli(w)) return true;
                uint wp; Win.GetWindowThreadProcessId(w, out wp);
                bool bizim = pidler.Contains(wp);
                if (!bizim && SinifAdi(w) == "ApplicationFrameWindow")
                {
                    Win.EnumChildWindows(w, (c, l2) =>
                    {
                        uint cp; Win.GetWindowThreadProcessId(c, out cp);
                        if (pidler.Contains(cp)) { bizim = true; return false; }
                        return true;
                    }, IntPtr.Zero);
                }
                if (!bizim) return true;
                Win.RECT r; Win.GetWindowRect(w, out r);
                long alan = (long)(r.Right - r.Left) * (r.Bottom - r.Top);
                if (alan > enIyiAlan) { enIyiAlan = alan; enIyi = w; }
                return true;
            }, IntPtr.Zero);
            return enIyi;
        }

        static bool Gizli(IntPtr w)
        {
            int c; return Win.DwmGetWindowAttribute(w, 14 /*DWMWA_CLOAKED*/, out c, 4) == 0 && c != 0;
        }

        static string SinifAdi(IntPtr w)
        {
            var sb = new StringBuilder(256); Win.GetClassName(w, sb, 256); return sb.ToString();
        }
    }

    static class Win
    {
        public delegate bool WindowProc(IntPtr hwnd, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumWindows(WindowProc proc, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr parent, WindowProc proc, IntPtr l);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hwnd, StringBuilder sb, int max);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int val, int size);

        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MONITORINFOEX
        {
            public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        public delegate bool MonitorProc(IntPtr hMonitor, IntPtr hdc, ref RECT r, IntPtr data);
        [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorProc proc, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX mi);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool EnumDisplaySettings(string device, int mode, ref DEVMODE dm);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hwnd);
    }

    // ---------- Ses cihazları ve oturumları (Core Audio) ----------
    class Cihaz { public string Id, Ad; }

    static class Ses
    {
        static IMMDeviceEnumerator Numaralandirici() { return (IMMDeviceEnumerator)new MMDeviceEnumeratorCo(); }

        static List<IMMDevice> AktifCikislar()
        {
            var liste = new List<IMMDevice>();
            IMMDeviceCollection col;
            Numaralandirici().EnumAudioEndpoints(0 /*eRender*/, 1 /*ACTIVE*/, out col);
            int n; col.GetCount(out n);
            for (int i = 0; i < n; i++) { IMMDevice d; col.Item(i, out d); liste.Add(d); }
            return liste;
        }

        public static List<Cihaz> CikisCihazlari()
        {
            var sonuc = new List<Cihaz>();
            foreach (var d in AktifCikislar())
            {
                string id; d.GetId(out id);
                sonuc.Add(new Cihaz { Id = id, Ad = Ad(d) });
            }
            return sonuc;
        }

        public static Cihaz VarsayilanCikis()
        {
            IMMDevice d;
            if (Numaralandirici().GetDefaultAudioEndpoint(0 /*eRender*/, 1 /*eMultimedia*/, out d) != 0 || d == null)
                return null;
            string id; d.GetId(out id);
            return new Cihaz { Id = id, Ad = Ad(d) };
        }

        static string Ad(IMMDevice d)
        {
            IPropertyStore ps;
            if (d.OpenPropertyStore(0, out ps) != 0) return "";
            var key = new PROPERTYKEY { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 };
            var pv = new PROPVARIANT();
            if (ps.GetValue(ref key, out pv) != 0) return "";
            string s = pv.vt == 31 ? Marshal.PtrToStringUni(pv.p) : "";
            PropVariantClear(ref pv);
            return s ?? "";
        }

        public static HashSet<uint> SesCalanProgramlar(Action<string> log = null)
        {
            var sonuc = new HashSet<uint>();
            var iid = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");
            foreach (var d in AktifCikislar())
            {
                string cihazAdi = log != null ? Ad(d) : null;
                object o;
                if (d.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) continue;
                var mgr = (IAudioSessionManager2)o;
                IAudioSessionEnumerator en;
                if (mgr.GetSessionEnumerator(out en) != 0) continue;
                int n; en.GetCount(out n);
                for (int i = 0; i < n; i++)
                {
                    object so;
                    if (en.GetSession(i, out so) != 0) continue;
                    var s = (IAudioSessionControl2)so;
                    int state; s.GetState(out state);
                    uint pid; s.GetProcessId(out pid);
                    if (state == 1 /*Active*/ && pid != 0)
                    {
                        sonuc.Add(pid);
                        if (log != null) log(string.Format("  pid {0} şu an şuradan çalıyor: {1}", pid, cihazAdi));
                    }
                }
            }
            return sonuc;
        }

        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT pv);
    }

    [StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid fmtid; public int pid; }
    [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public ushort vt, r1, r2, r3; public IntPtr p; public IntPtr p2; }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCo { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection col);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice dev);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out int n);
        [PreserveSig] int Item(int i, out IMMDevice d);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr prm, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore ps);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int n);
        [PreserveSig] int GetAt(int i, out PROPERTYKEY k);
        [PreserveSig] int GetValue(ref PROPERTYKEY k, out PROPVARIANT v);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr g, int f, out IntPtr c);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr g, int f, out IntPtr v);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator e);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int n);
        [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s);
    }

    [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName(out IntPtr a);
        [PreserveSig] int SetDisplayName(IntPtr a, IntPtr b);
        [PreserveSig] int GetIconPath(out IntPtr a);
        [PreserveSig] int SetIconPath(IntPtr a, IntPtr b);
        [PreserveSig] int GetGroupingParam(out Guid g);
        [PreserveSig] int SetGroupingParam(IntPtr a, IntPtr b);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr a);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr a);
        [PreserveSig] int GetSessionIdentifier(out IntPtr a);
        [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr a);
        [PreserveSig] int GetProcessId(out uint pid);
    }

    // ---------- Program başına ses çıkışı (Windows'un "Ses karıştırıcı" ayarının kullandığı arayüz) ----------
    static class Politika
    {
        const string Onek = @"\\?\SWD#MMDEVAPI#";
        const string Sonek = "#{e6327cad-dcec-4949-ae8a-991e976a79d2}";
        static IAudioPolicyConfigFactory fabrika;

        static IAudioPolicyConfigFactory Fabrika()
        {
            if (fabrika != null) return fabrika;
            const string sinif = "Windows.Media.Internal.AudioPolicyConfig";
            IntPtr h; WindowsCreateString(sinif, (uint)sinif.Length, out h);
            try
            {
                var iid = typeof(IAudioPolicyConfigFactory).GUID;
                object o; RoGetActivationFactory(h, ref iid, out o);
                fabrika = (IAudioPolicyConfigFactory)o;
            }
            finally { WindowsDeleteString(h); }
            return fabrika;
        }

        // cihazId null ise program varsayılan hoparlöre döner.
        public static void Ayarla(uint pid, string cihazId)
        {
            IntPtr h = IntPtr.Zero;
            if (cihazId != null) { string tam = Onek + cihazId + Sonek; WindowsCreateString(tam, (uint)tam.Length, out h); }
            try
            {
                foreach (int rol in new[] { 0 /*eConsole*/, 1 /*eMultimedia*/ })
                {
                    int hr = Fabrika().SetPersistedDefaultAudioEndpoint(pid, 0 /*eRender*/, rol, h);
                    if (hr != 0) Marshal.ThrowExceptionForHR(hr);
                }
            }
            finally { if (h != IntPtr.Zero) WindowsDeleteString(h); }
        }

        public static string Al(uint pid)
        {
            IntPtr h;
            if (Fabrika().GetPersistedDefaultAudioEndpoint(pid, 0, 1, out h) != 0 || h == IntPtr.Zero) return null;
            try { uint len; return Marshal.PtrToStringUni(WindowsGetStringRawBuffer(h, out len), (int)len); }
            finally { WindowsDeleteString(h); }
        }

        // Kendi işlemimiz için ayarla, geri oku, temizle: arayüzün bu Windows sürümünde çalıştığını doğrular.
        public static string KendiniTest(List<Cihaz> cihazlar)
        {
            try
            {
                uint pid = (uint)Process.GetCurrentProcess().Id;
                var c = cihazlar.First();
                Ayarla(pid, c.Id);
                string okunan = Al(pid);
                Ayarla(pid, null);
                string sonra = Al(pid);
                bool ok = okunan != null && okunan.Contains(c.Id) && sonra == null;
                return (ok ? "BAŞARILI" : "BAŞARISIZ") + " (okunan: " + okunan + ", temizlendikten sonra: " + (sonra ?? "boş") + ")";
            }
            catch (Exception ex) { return "HATA: " + ex.Message; }
        }

        [DllImport("combase.dll", PreserveSig = false)]
        static extern void RoGetActivationFactory(IntPtr classId, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object factory);
        [DllImport("combase.dll", PreserveSig = false, CharSet = CharSet.Unicode)]
        static extern void WindowsCreateString(string s, uint len, out IntPtr h);
        [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr h);
        [DllImport("combase.dll")] static extern IntPtr WindowsGetStringRawBuffer(IntPtr h, out uint len);
    }

    // Windows 10 21H2 ve sonrası (Windows 11 dahil). İlk 3 boş metot IInspectable'ın metotlarıdır.
    [ComImport, Guid("ab3d4648-e242-459f-b02f-541c70306324"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioPolicyConfigFactory
    {
        void GetIids(); void GetRuntimeClassName(); void GetTrustLevel();
        void m01(); void m02(); void m03(); void m04(); void m05(); void m06(); void m07(); void m08(); void m09(); void m10();
        void m11(); void m12(); void m13(); void m14(); void m15(); void m16(); void m17(); void m18(); void m19();
        [PreserveSig] int SetPersistedDefaultAudioEndpoint(uint pid, int flow, int role, IntPtr deviceId);
        [PreserveSig] int GetPersistedDefaultAudioEndpoint(uint pid, int flow, int role, out IntPtr deviceId);
        [PreserveSig] int ClearAllPersistedApplicationDefaultEndpoints();
    }
}
