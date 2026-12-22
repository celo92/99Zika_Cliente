// Zika 99z Launcher - vira o "Zika 99z.exe". Atualiza os arquivos e abre o jogo real.
// Compilar com Compilar.bat (usa o csc.exe que ja vem no Windows). C# 5 / .NET 4.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("Zika 99z")]
[assembly: AssemblyDescription("Zika 99z - Atualizador e Launcher")]
[assembly: AssemblyProduct("Zika 99z")]
[assembly: AssemblyCompany("Zika 99z")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new LauncherForm(args));
    }
}

class Item
{
    public string Rel;
    public string Url;     // url completa opcional (campo "url" do manifesto)
    public string Sha;
    public long Size;
    public string Local;
}

class LauncherForm : Form
{
    Label lblStatus;
    Label lblFile;
    ProgressBar bar;
    string[] gameArgs;
    string root;
    string selfPath;
    string gameExe = "Zika 99z Game.exe";

    public LauncherForm(string[] args)
    {
        gameArgs = args;
        selfPath = Path.GetFullPath(Application.ExecutablePath);
        root = Path.GetDirectoryName(selfPath);

        Text = "Zika 99z - Atualizador";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ControlBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(420, 105);

        lblStatus = new Label();
        lblStatus.Left = 12; lblStatus.Top = 12; lblStatus.Width = 396; lblStatus.Height = 20;
        lblStatus.Text = "Iniciando...";

        lblFile = new Label();
        lblFile.Left = 12; lblFile.Top = 34; lblFile.Width = 396; lblFile.Height = 18;
        lblFile.ForeColor = SystemColors.GrayText;

        bar = new ProgressBar();
        bar.Left = 12; bar.Top = 62; bar.Width = 396; bar.Height = 24;
        bar.Minimum = 0; bar.Maximum = 1000;

        Controls.Add(lblStatus);
        Controls.Add(lblFile);
        Controls.Add(bar);

        Shown += delegate
        {
            Thread t = new Thread(Worker);
            t.IsBackground = true;
            t.Start();
        };
    }

    // ---------- helpers de interface (thread-safe) ----------
    void UI(Action a)
    {
        if (IsDisposed) return;
        try { if (InvokeRequired) Invoke(a); else a(); } catch (Exception) { }
    }
    void Status(string s) { UI(delegate { lblStatus.Text = s; }); }
    void FileLabel(string s) { UI(delegate { lblFile.Text = s; }); }
    void Progress(double frac)
    {
        if (frac < 0) frac = 0; if (frac > 1) frac = 1;
        int v = (int)(frac * 1000);
        UI(delegate { bar.Value = v; });
    }
    bool Ask(string msg)
    {
        bool r = false;
        UI(delegate { r = MessageBox.Show(this, msg, "Zika 99z", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes; });
        return r;
    }
    void Error(string msg)
    {
        UI(delegate { MessageBox.Show(this, msg, "Zika 99z", MessageBoxButtons.OK, MessageBoxIcon.Error); });
    }
    void Quit() { UI(delegate { Close(); }); }

    // ---------- fluxo principal ----------
    void Worker()
    {
        try
        {
            try { string old = selfPath + ".old"; if (File.Exists(old)) File.Delete(old); } catch (Exception) { }

            string baseUrl = "";
            Dictionary<string, object> cfg = ReadJson(File.ReadAllText(Path.Combine(root, "config.json")));
            if (cfg.ContainsKey("Executable") && !string.IsNullOrEmpty(Convert.ToString(cfg["Executable"])))
                gameExe = Convert.ToString(cfg["Executable"]);
            if (cfg.ContainsKey("UpdateUrl")) baseUrl = Convert.ToString(cfg["UpdateUrl"]).Trim();

            if (baseUrl.Length == 0 || baseUrl.IndexOf("SEU-SITE", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                StartGame();
                return;
            }
            if (!baseUrl.EndsWith("/")) baseUrl += "/";

            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2

            Status("Verificando atualizações...");
            string version = "?";
            List<Item> todo = new List<Item>();
            try
            {
                string json;
                HttpWebRequest rq = (HttpWebRequest)WebRequest.Create(baseUrl + "files.json?t=" + DateTime.UtcNow.Ticks);
                rq.UserAgent = "Zika99zLauncher";
                rq.Timeout = 15000;
                rq.Headers.Add("Cache-Control", "no-cache");
                using (WebResponse rs = rq.GetResponse())
                using (StreamReader sr = new StreamReader(rs.GetResponseStream(), Encoding.UTF8))
                    json = sr.ReadToEnd();

                Dictionary<string, object> m = ReadJson(json);
                if (m.ContainsKey("version")) version = Convert.ToString(m["version"]);

                List<object> files = new List<object>();
                foreach (object o in (IEnumerable)m["files"]) files.Add(o);

                string rootFull = Path.GetFullPath(root).TrimEnd('\\') + "\\";
                for (int i = 0; i < files.Count; i++)
                {
                    Dictionary<string, object> f = (Dictionary<string, object>)files[i];
                    Item it = new Item();
                    it.Rel = Convert.ToString(f["path"]).Replace('/', '\\');
                    it.Sha = Convert.ToString(f["sha256"]);
                    it.Size = Convert.ToInt64(f["size"]);
                    it.Url = f.ContainsKey("url") && f["url"] != null ? Convert.ToString(f["url"]) : null;
                    if (it.Url != null && it.Url.Length == 0) it.Url = null;
                    it.Local = Path.GetFullPath(Path.Combine(root, it.Rel));
                    if (!it.Local.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase)) continue; // seguranca

                    FileLabel(it.Rel);
                    Progress((double)i / Math.Max(1, files.Count));
                    bool need = true;
                    if (File.Exists(it.Local) && new FileInfo(it.Local).Length == it.Size)
                        need = !string.Equals(Sha256(it.Local), it.Sha, StringComparison.OrdinalIgnoreCase);
                    if (need) todo.Add(it);
                }
            }
            catch (Exception ex)
            {
                Status("Sem conexão com o servidor. Abrindo o jogo...");
                FileLabel(ex.Message);
                Thread.Sleep(1500);
                StartGame();
                return;
            }

            if (todo.Count == 0)
            {
                Progress(1);
                Status("Cliente atualizado (versão " + version + ").");
                Thread.Sleep(400);
                StartGame();
                return;
            }

            long total = 0;
            foreach (Item it in todo) total += it.Size;
            long done = 0;
            int failed = 0;
            string lastError = "";

            for (int i = 0; i < todo.Count; i++)
            {
                Item it = todo[i];
                Status("Atualizando " + (i + 1) + "/" + todo.Count + " (versão " + version + ")");
                FileLabel(it.Rel);
                string tmp = it.Local + ".download";
                try
                {
                    string dir = Path.GetDirectoryName(it.Local);
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                    string url = it.Url;
                    if (url == null)
                    {
                        string[] parts = it.Rel.Replace('\\', '/').Split('/');
                        for (int p = 0; p < parts.Length; p++) parts[p] = Uri.EscapeDataString(parts[p]);
                        url = baseUrl + string.Join("/", parts);
                    }

                    long before = done;
                    Download(url, tmp, delegate(long got) { Progress((double)(before + got) / Math.Max(1, total)); });

                    if (!string.Equals(Sha256(tmp), it.Sha, StringComparison.OrdinalIgnoreCase))
                        throw new Exception("arquivo corrompido no download (hash diferente)");

                    Replace(tmp, it.Local);
                    done += it.Size;
                }
                catch (Exception ex)
                {
                    failed++;
                    lastError = it.Rel + ": " + ex.Message;
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
                }
            }

            Progress(1);
            if (failed > 0)
            {
                if (!Ask("Algumas atualizações falharam (" + failed + ").\n\n" + lastError +
                         "\n\nSe o jogo estiver aberto, feche e tente de novo.\nAbrir o jogo mesmo assim?"))
                {
                    Quit();
                    return;
                }
            }
            else
            {
                Status("Atualização concluída (versão " + version + ").");
                Thread.Sleep(500);
            }
            StartGame();
        }
        catch (Exception ex)
        {
            Error("Erro no atualizador:\n" + ex.Message);
            Quit();
        }
    }

    // ---------- util ----------
    static Dictionary<string, object> ReadJson(string text)
    {
        JavaScriptSerializer ser = new JavaScriptSerializer();
        ser.MaxJsonLength = int.MaxValue;
        return (Dictionary<string, object>)ser.DeserializeObject(text);
    }

    static string Sha256(string path)
    {
        using (FileStream fs = File.OpenRead(path))
        using (SHA256 sha = SHA256.Create())
        {
            byte[] h = sha.ComputeHash(fs);
            StringBuilder sb = new StringBuilder();
            foreach (byte b in h) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }

    static void Download(string url, string dest, Action<long> onBytes)
    {
        HttpWebRequest rq = (HttpWebRequest)WebRequest.Create(url);
        rq.UserAgent = "Zika99zLauncher";
        rq.Timeout = 30000;
        rq.ReadWriteTimeout = 30000;
        using (WebResponse rs = rq.GetResponse())
        using (Stream src = rs.GetResponseStream())
        using (FileStream dst = File.Create(dest))
        {
            byte[] buf = new byte[81920];
            long got = 0;
            int n;
            DateTime last = DateTime.MinValue;
            while ((n = src.Read(buf, 0, buf.Length)) > 0)
            {
                dst.Write(buf, 0, n);
                got += n;
                if ((DateTime.UtcNow - last).TotalMilliseconds > 80) { onBytes(got); last = DateTime.UtcNow; }
            }
            onBytes(got);
        }
    }

    // Troca o arquivo. O proprio launcher (em execucao) nao pode ser sobrescrito,
    // mas pode ser renomeado: vira "Zika 99z.exe.old" e e apagado na proxima abertura.
    void Replace(string tmp, string target)
    {
        if (string.Equals(Path.GetFullPath(target), selfPath, StringComparison.OrdinalIgnoreCase))
        {
            string old = selfPath + ".old";
            if (File.Exists(old)) File.Delete(old);
            File.Move(selfPath, old);
            File.Move(tmp, selfPath);
        }
        else
        {
            File.Copy(tmp, target, true);
            File.Delete(tmp);
        }
    }

    static string Quote(string s)
    {
        if (s.Length > 0 && s.IndexOfAny(new char[] { ' ', '\t', '"' }) < 0) return s;
        return "\"" + s.Replace("\"", "\\\"") + "\"";
    }

    void StartGame()
    {
        string path = Path.Combine(root, gameExe);
        if (!File.Exists(path))
        {
            Error("Não encontrei o arquivo do jogo:\n" + path);
            Quit();
            return;
        }
        List<string> q = new List<string>();
        foreach (string a in gameArgs) q.Add(Quote(a));

        Status("Abrindo o jogo...");
        ProcessStartInfo psi = new ProcessStartInfo(path);
        psi.WorkingDirectory = root;
        psi.Arguments = string.Join(" ", q.ToArray());
        psi.UseShellExecute = false;
        try { Process.Start(psi); }
        catch (Exception ex) { Error("Não consegui abrir o jogo:\n" + ex.Message); }
        Quit();
    }
}
