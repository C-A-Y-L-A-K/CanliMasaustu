using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace Wallpaper.Core
{
    /// <summary>
    /// Windows'un uygulama başına ses düzeyi (Ses Karıştırıcısı'ndaki ayar). Core Audio (WASAPI) oturumları üzerinden
    /// belirli bir programın (ör. Spotify) sesini okur/ayarlar; sistemin genel sesine dokunmaz.
    /// </summary>
    static class SesOturumu
    {
        /// <summary>Programın ses düzeyi (0..1); programın açık bir ses oturumu yoksa null.</summary>
        public static float? Oku(string surecAdi)
        {
            float? sonuc = null;
            Gez(surecAdi, v => { float d; if (v.GetMasterVolume(out d) == 0) sonuc = d; });
            return sonuc;
        }

        /// <summary>Programın ses düzeyini ayarlar. Oturum bulunduysa true.</summary>
        public static bool Ayarla(string surecAdi, float seviye)
        {
            bool bulundu = false;
            var bos = Guid.Empty;
            Gez(surecAdi, v => { v.SetMasterVolume(Math.Max(0, Math.Min(1, seviye)), ref bos); bulundu = true; });
            return bulundu;
        }

        /// <summary>Varsayılan hoparlördeki ses oturumlarını gezer; adı eşleşen süreçlerinkine işlem uygular.</summary>
        static void Gez(string surecAdi, Action<ISimpleAudioVolume> islem)
        {
            var pidler = Process.GetProcessesByName(surecAdi).Select(p => (uint)p.Id).ToList();
            if (pidler.Count == 0) return;
            try
            {
                var numaralandirici = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                IMMDevice cihaz;
                if (numaralandirici.GetDefaultAudioEndpoint(0 /* eRender */, 1 /* eMultimedia */, out cihaz) != 0) return;
                var iid = typeof(IAudioSessionManager2).GUID;
                object o;
                if (cihaz.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out o) != 0) return;
                var yonetici = (IAudioSessionManager2)o;
                IAudioSessionEnumerator oturumlar;
                if (yonetici.GetSessionEnumerator(out oturumlar) != 0) return;
                int sayi; oturumlar.GetCount(out sayi);
                for (int i = 0; i < sayi; i++)
                {
                    IAudioSessionControl2 oturum;
                    if (oturumlar.GetSession(i, out oturum) != 0 || oturum == null) continue;
                    uint pid; oturum.GetProcessId(out pid);
                    if (pidler.Contains(pid)) islem((ISimpleAudioVolume)oturum);
                }
            }
            catch { /* ses aygıtı yoksa vb. */ }
        }

        // ----- Core Audio COM arayüzleri (yalnızca kullanılan yöntemler, sıra önemli) -----

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCom { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int akis, int durum, out IntPtr cihazlar);
            [PreserveSig] int GetDefaultAudioEndpoint(int akis, int rol, out IMMDevice cihaz);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr param, [MarshalAs(UnmanagedType.IUnknown)] out object arayuz);
        }

        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionManager2
        {
            [PreserveSig] int GetAudioSessionControl(IntPtr guid, int bayrak, out IntPtr kontrol);
            [PreserveSig] int GetSimpleAudioVolume(IntPtr guid, int bayrak, out IntPtr ses);
            [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator numaralandirici);
        }

        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionEnumerator
        {
            [PreserveSig] int GetCount(out int sayi);
            [PreserveSig] int GetSession(int sira, out IAudioSessionControl2 oturum);
        }

        [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionControl2
        {
            // IAudioSessionControl
            [PreserveSig] int GetState(out int durum);
            [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string ad);
            [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string ad, ref Guid baglam);
            [PreserveSig] int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string yol);
            [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string yol, ref Guid baglam);
            [PreserveSig] int GetGroupingParam(out Guid grup);
            [PreserveSig] int SetGroupingParam(ref Guid grup, ref Guid baglam);
            [PreserveSig] int RegisterAudioSessionNotification(IntPtr bildirim);
            [PreserveSig] int UnregisterAudioSessionNotification(IntPtr bildirim);
            // IAudioSessionControl2
            [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string kimlik);
            [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string kimlik);
            [PreserveSig] int GetProcessId(out uint pid);
        }

        [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISimpleAudioVolume
        {
            [PreserveSig] int SetMasterVolume(float seviye, ref Guid baglam);
            [PreserveSig] int GetMasterVolume(out float seviye);
        }
    }
}
