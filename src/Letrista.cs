using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace DockPropio
{
    sealed class Verso { public double En; public string Texto; }

    // Letra con tiempos, de lrclib.net. Apagado de fabrica: para buscarla hay que enviar el titulo, el artista y la duracion.
    static class Letrista
    {
        static readonly Dictionary<string, List<Verso>> vistas = new Dictionary<string, List<Verso>>();
        // Cada renglon empieza con uno o varios tiempos: [01:23.45]
        public static List<Verso> Entender(string s)
        {
            List<Verso> l = new List<Verso>(); if (s == null) return l;
            foreach (string r in s.Replace("\r", "").Split('\n'))
            {
                MatchCollection m = Regex.Matches(r, @"\G\s*\[(\d+):(\d+(?:[.:]\d+)?)\]"); if (m.Count == 0) continue; string t = r.Substring(m[m.Count - 1].Index + m[m.Count - 1].Length).Trim();
                foreach (Match q in m) l.Add(new Verso { En = int.Parse(q.Groups[1].Value) * 60 + double.Parse(q.Groups[2].Value.Replace(':', '.'), CultureInfo.InvariantCulture), Texto = t == "" ? "♪" : t });
            }
            l.Sort(delegate(Verso a, Verso b) { return a.En.CompareTo(b.En); }); return l;
        }
        public static int Cual(List<Verso> l, double t) { int i = -1; while (i + 1 < l.Count && l[i + 1].En <= t + .15) i++; return i; }
        // Los videos anaden cosas al titulo que no son de la cancion.
        public static string Limpio(string t) { t = Regex.Replace(t, @"\s*[\(\[][^\)\]]*(oficial|official|video|vídeo|lyric|letra|audio|remaster|visualizer|4k|hd)[^\)\]]*[\)\]]", "", RegexOptions.IgnoreCase); return t.Trim() == "" ? t : t.Trim(); }
        static object Pedir(string u)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; HttpWebRequest r = (HttpWebRequest)WebRequest.Create(u); r.Timeout = r.ReadWriteTimeout = 9000; r.UserAgent = "MusicPlayer/1.0"; r.AutomaticDecompression = DecompressionMethods.GZip;
            try { using (WebResponse w = r.GetResponse()) using (StreamReader s = new StreamReader(w.GetResponseStream(), Encoding.UTF8)) return new JavaScriptSerializer { MaxJsonLength = 8000000 }.DeserializeObject(s.ReadToEnd()); }
            catch (WebException x) { HttpWebResponse w = x.Response as HttpWebResponse; if (w != null && w.StatusCode == HttpStatusCode.NotFound) return null; throw; }
        }
        static List<Verso> De(object o) { Dictionary<string, object> d = o as Dictionary<string, object>; object s; return d != null && d.TryGetValue("syncedLyrics", out s) ? Entender(s as string) : new List<Verso>(); }
        public static List<Verso> Buscar(string titulo, string artista, double dura)
        {
            string t = Limpio(titulo), k = t + "|" + artista + "|" + (int)dura; List<Verso> l; lock (vistas) if (vistas.TryGetValue(k, out l)) return l;
            string q = "track_name=" + Uri.EscapeDataString(t) + "&artist_name=" + Uri.EscapeDataString(artista); l = new List<Verso>(); if (dura > 1) l = De(Pedir("https://lrclib.net/api/get?" + q + "&duration=" + (int)Math.Round(dura)));
            if (l.Count == 0) { IEnumerable s = Pedir("https://lrclib.net/api/search?" + q) as IEnumerable; if (s != null) foreach (object o in s) { Dictionary<string, object> d = o as Dictionary<string, object>; object du; if (d == null) continue; if (dura > 1 && d.TryGetValue("duration", out du) && du != null && Math.Abs(Convert.ToDouble(du, CultureInfo.InvariantCulture) - dura) > 4) continue; l = De(o); if (l.Count > 0) break; } }
            lock (vistas) { if (vistas.Count > 40) vistas.Clear(); vistas[k] = l; } return l;
        }
        public static void Buscar(string titulo, string artista, double dura, Action<List<Verso>> fin) { ThreadPool.QueueUserWorkItem(delegate { List<Verso> l; try { l = Buscar(titulo, artista, dura); } catch (Exception) { l = null; } fin(l); }); }
    }
}