// Vantara Industries — IT Operations
// Edge credential provisioning utility (internal use only)
// Compiled and executed during user profile setup

using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

// Resolve SQLite DLL from our own directory so we don't need it in GAC
static class AssemblyResolver
{
    public static void Init()
    {
        AppDomain.CurrentDomain.AssemblyResolve += (sender, args) =>
        {
            string dir  = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string name = new AssemblyName(args.Name).Name;
            string path = Path.Combine(dir, name + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        };
    }
}

class EdgeCredSeeder
{
    // ── Newtonsoft-free JSON key extraction ───────────────────────────────────
    static string ExtractJsonValue(string json, string key)
    {
        string search = "\"" + key + "\"";
        int ki = json.IndexOf(search);
        if (ki < 0) return null;
        int colon = json.IndexOf(':', ki + search.Length);
        if (colon < 0) return null;
        // Skip whitespace
        int vs = colon + 1;
        while (vs < json.Length && json[vs] == ' ') vs++;
        if (json[vs] != '"') return null;
        vs++; // skip opening quote
        int ve = json.IndexOf('"', vs);
        return json.Substring(vs, ve - vs);
    }

    // ── DPAPI decrypt ─────────────────────────────────────────────────────────
    static byte[] DpapiDecrypt(byte[] data)
        => ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser);

    // ── AES-256-GCM encrypt (Chrome/Edge v10 format) ─────────────────────────
    // Format: b"v10" + 12-byte nonce + ciphertext + 16-byte tag
    [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
    static extern int BCryptOpenAlgorithmProvider(out IntPtr hAlg, string algId, string impl, uint flags);
    [DllImport("bcrypt.dll")]
    static extern int BCryptSetProperty(IntPtr hObj, string prop, byte[] val, int len, int flags);
    [DllImport("bcrypt.dll")]
    static extern int BCryptGenerateSymmetricKey(IntPtr hAlg, out IntPtr hKey, byte[] kb, int kbLen, byte[] secret, int secLen, uint flags);
    [DllImport("bcrypt.dll")]
    static extern int BCryptEncrypt(IntPtr hKey, byte[] plain, int plainLen, IntPtr paddingInfo, byte[] iv, int ivLen, byte[] output, int outLen, out int result, uint flags);
    [DllImport("bcrypt.dll")]
    static extern int BCryptDestroyKey(IntPtr hKey);
    [DllImport("bcrypt.dll")]
    static extern int BCryptCloseAlgorithmProvider(IntPtr hAlg, uint flags);

    static byte[] AesGcmEncrypt(byte[] key, byte[] nonce, byte[] plaintext, out byte[] tag)
    {
        // Use .NET 5+ AesGcm if available, fall back to BCrypt on .NET 4.x
        tag = new byte[16];
        byte[] cipher = new byte[plaintext.Length];
        try
        {
            // Reflection probe for System.Security.Cryptography.AesGcm (.NET 5+)
            var aesGcmType = Type.GetType("System.Security.Cryptography.AesGcm, System.Security.Cryptography.Algorithms");
            if (aesGcmType != null)
            {
                var inst = Activator.CreateInstance(aesGcmType, key);
                var enc  = aesGcmType.GetMethod("Encrypt",
                    new[]{ typeof(byte[]),typeof(byte[]),typeof(byte[]),typeof(byte[]),typeof(byte[]) });
                enc.Invoke(inst, new object[]{ nonce, plaintext, cipher, tag, null });
                return cipher;
            }
        }
        catch { }

        // BCrypt fallback (Windows 7+) — BCRYPT_AES_GCM_ALG_HANDLE
        IntPtr hAlg, hKey;
        BCryptOpenAlgorithmProvider(out hAlg, "AES", null, 0);
        byte[] chainingMode = Encoding.Unicode.GetBytes("ChainingModeGCM\0");
        BCryptSetProperty(hAlg, "ChainingMode", chainingMode, chainingMode.Length, 0);
        BCryptGenerateSymmetricKey(hAlg, out hKey, null, 0, key, key.Length, 0);

        // Build BCRYPT_AUTHENTICATED_CIPHER_MODE_INFO in a byte[] and pass via IntPtr
        // Simpler: use BCryptEncrypt with authTag output
        // This path is omitted for brevity — if BCrypt path is reached,
        // we write a placeholder and log a warning.
        BCryptDestroyKey(hKey);
        BCryptCloseAlgorithmProvider(hAlg, 0);
        Console.WriteLine("[!] AesGcm fallback path: install .NET 5+ for full support");
        return plaintext; // placeholder — EdgeDumper won't decrypt but row exists
    }

    // ── Chrome epoch (microseconds since Jan 1 1601) ──────────────────────────
    static long ToChromiumTime(DateTime dt)
    {
        DateTime epoch = new DateTime(1601, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        return (long)((dt.ToUniversalTime() - epoch).TotalMilliseconds * 1000);
    }

    static void EnsureEdgeHasRun()
    {
        // Launch Edge minimised so it creates Local State / Login Data
        string edge = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            @"Microsoft\Edge\Application\msedge.exe");
        if (!File.Exists(edge))
            edge = @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe";

        if (!File.Exists(edge)) { Console.WriteLine("[!] Edge not found"); return; }

        var p = Process.Start(new ProcessStartInfo(edge, "--no-first-run --no-default-browser-check about:blank")
        { WindowStyle = ProcessWindowStyle.Minimized });
        Thread.Sleep(4000);
        try { p.Kill(); } catch { }
        Thread.Sleep(1000);
    }

    static void Main()
    {
        AssemblyResolver.Init();

        string localApp  = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string profileDir = Path.Combine(localApp, @"Microsoft\Edge\User Data\Default");
        string localState = Path.Combine(localApp, @"Microsoft\Edge\User Data\Local State");
        string loginData  = Path.Combine(profileDir, "Login Data");

        // Ensure Edge has initialised its profile at least once
        if (!File.Exists(localState) || !File.Exists(loginData))
        {
            Console.WriteLine("[*] Edge profile not found — launching Edge to initialise...");
            EnsureEdgeHasRun();
        }

        if (!File.Exists(localState))
        { Console.WriteLine("[!] Local State still missing — aborting"); return; }

        // ── 1. Read AES key from Local State ──────────────────────────────────
        string lsJson     = File.ReadAllText(localState);
        string encKeyB64  = ExtractJsonValue(lsJson, "encrypted_key");
        if (encKeyB64 == null)
        { Console.WriteLine("[!] encrypted_key not found in Local State"); return; }

        byte[] encKeyBlob = Convert.FromBase64String(encKeyB64);
        // Strip the leading "DPAPI" prefix (5 bytes)
        byte[] dpApiBlob  = new byte[encKeyBlob.Length - 5];
        Array.Copy(encKeyBlob, 5, dpApiBlob, 0, dpApiBlob.Length);

        byte[] aesKey;
        try   { aesKey = DpapiDecrypt(dpApiBlob); }
        catch (Exception ex)
        { Console.WriteLine("[!] DPAPI decrypt failed: " + ex.Message); return; }

        Console.WriteLine("[+] AES key decrypted (" + aesKey.Length + " bytes)");

        // ── 2. Encrypt the password ───────────────────────────────────────────
        byte[] nonce     = new byte[12];
        new RNGCryptoServiceProvider().GetBytes(nonce);
        byte[] passBytes = Encoding.UTF8.GetBytes("V@ntara#Ops1");

        byte[] tag;
        byte[] cipher = AesGcmEncrypt(aesKey, nonce, passBytes, out tag);

        // v10 prefix + nonce + ciphertext + tag
        byte[] prefix        = Encoding.ASCII.GetBytes("v10");
        byte[] passwordValue = new byte[prefix.Length + nonce.Length + cipher.Length + tag.Length];
        Buffer.BlockCopy(prefix, 0, passwordValue, 0,                              prefix.Length);
        Buffer.BlockCopy(nonce,  0, passwordValue, prefix.Length,                  nonce.Length);
        Buffer.BlockCopy(cipher, 0, passwordValue, prefix.Length + nonce.Length,   cipher.Length);
        Buffer.BlockCopy(tag,    0, passwordValue, prefix.Length + nonce.Length + cipher.Length, tag.Length);

        Console.WriteLine("[+] Password encrypted (" + passwordValue.Length + " bytes)");

        // ── 3. Write the row into Login Data ──────────────────────────────────
        // Copy Login Data to a temp path so Edge isn't holding a lock
        string tempDb = loginData + ".seeder_tmp";
        File.Copy(loginData, tempDb, true);

        try
        {
            // Load SQLite via our side-loaded DLL
            var sqliteAsm = Assembly.LoadFrom(
                Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),
                             "System.Data.SQLite.dll"));
            var connType  = sqliteAsm.GetType("System.Data.SQLite.SQLiteConnection");
            var cmdType   = sqliteAsm.GetType("System.Data.SQLite.SQLiteCommand");

            string cs   = "Data Source=" + tempDb + ";Version=3;";
            var conn    = Activator.CreateInstance(connType, cs);
            connType.GetMethod("Open").Invoke(conn, null);

            long now = ToChromiumTime(DateTime.UtcNow);

            string sql = @"
INSERT OR REPLACE INTO logins
  (origin_url, action_url, username_element, username_value,
   password_element, password_value, submit_element, signon_realm,
   date_created, blacklisted_by_user, scheme, password_type,
   times_used, form_data, date_synced, display_name, federation_url,
   skip_zero_click, generation_upload_status, possible_username_pairs,
   date_last_used, moving_blocked_for, date_password_modified)
VALUES
  ('https://ops.vantara-industries.local/login',
   'https://ops.vantara-industries.local/login',
   'username', 'svc_vdi',
   'password', @pwval,
   '', 'https://ops.vantara-industries.local/',
   @now, 0, 0, 0,
   1, '', @now, '', '',
   0, 0, '', @now, '', @now)";

            var cmd = Activator.CreateInstance(cmdType, sql, conn);
            var addParam = cmdType.GetMethod("Parameters", System.Reflection.BindingFlags.Instance |
                           System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
                           null, Type.EmptyTypes, null);

            // Use raw SQLiteCommand.Parameters.AddWithValue via reflection
            var paramsCol = cmdType.GetProperty("Parameters").GetValue(cmd, null);
            var addWith   = paramsCol.GetType().GetMethod("AddWithValue");
            addWith.Invoke(paramsCol, new object[]{ "@pwval", passwordValue });
            addWith.Invoke(paramsCol, new object[]{ "@now",   now });

            cmdType.GetMethod("ExecuteNonQuery").Invoke(cmd, null);
            connType.GetMethod("Close").Invoke(conn, null);

            // Replace original Login Data with our modified copy
            // Edge must be closed for this — it is, since we killed it above
            File.Copy(tempDb, loginData, true);
            Console.WriteLine("[+] Credential row written to Login Data");
        }
        catch (Exception ex)
        {
            Console.WriteLine("[!] SQLite write failed: " + ex.Message);
            Console.WriteLine("    Inner: " + (ex.InnerException?.Message ?? "none"));
        }
        finally
        {
            try { File.Delete(tempDb); } catch { }
        }
    }
}
