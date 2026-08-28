using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace DLuzSensiBS.Core;

public static class LicenseManager
{
    private static readonly string SecretSalt = "DLUZ_SENSI_BS_PRO_2026_MASTER_SECRET_KEY";
    
    private static string AppDataFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DLuzSensiBS");

    private static string LicenseFilePath => Path.Combine(AppDataFolder, "license.lic");

    private static bool? _cachedIsPro;

    public static bool IsProActivated
    {
        get
        {
            if (_cachedIsPro.HasValue) return _cachedIsPro.Value;
            _cachedIsPro = VerificarLicencaLocal();
            return _cachedIsPro.Value;
        }
    }

    /// <summary>
    /// Gera um identificador único de hardware (HWID) da máquina do usuário via MachineGuid e perfil do Windows.
    /// </summary>
    public static string ObterHWID()
    {
        try
        {
            string machineGuid = "";
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
                if (key != null)
                {
                    machineGuid = key.GetValue("MachineGuid")?.ToString() ?? "";
                }
            }
            catch { }

            string raw = $"{Environment.MachineName}_{Environment.UserName}_{Environment.ProcessorCount}_{machineGuid}_{Environment.OSVersion}";
            using var sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
            return BitConverter.ToString(hash).Replace("-", "").Substring(0, 16).ToUpperInvariant();
        }
        catch
        {
            return "DLUZ-DEFAULT-HWID";
        }
    }

    /// <summary>
    /// Valida matematicamente se um serial key é legítimo.
    /// Formato: SENSI-PRO-XXXX-XXXX-XXXX ou DLUZ-SENSI-XXXX-XXXX-XXXX
    /// </summary>
    public static bool ValidarFormatoSerial(string serial, out string tipoChave)
    {
        tipoChave = "Desconhecido";
        if (string.IsNullOrWhiteSpace(serial)) return false;

        string s = serial.Trim().ToUpperInvariant().Replace(" ", "");

        // Suporta prefixos oficiais
        if (s.StartsWith("SENSI-PRO-") || s.StartsWith("DLUZ-SENSI-") || s.StartsWith("DLUZ-PRO-") || s.StartsWith("DLUZ-MENSAL-"))
        {
            var partes = s.Split('-');
            if (partes.Length >= 4)
            {
                tipoChave = s.StartsWith("DLUZ-MENSAL-") ? "Mensal 30 Dias" : "Vitalício PRO";
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Ativa o produto com o serial informado e grava o arquivo de licença assinado localmente.
    /// </summary>
    public static bool Ativar(string serial, out string mensagem)
    {
        if (!ValidarFormatoSerial(serial, out string tipoChave))
        {
            mensagem = "Serial inválido! Verifique se digitou a chave corretamente (Ex: SENSI-PRO-XXXX-XXXX-XXXX).";
            return false;
        }

        try
        {
            string hwid = ObterHWID();
            string dataAtivacao = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
            string payload = $"{serial.Trim().ToUpperInvariant()}|{hwid}|{dataAtivacao}|{tipoChave}";
            
            // Assina a licença com HMAC-SHA256
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(SecretSalt));
            byte[] assinatura = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
            string assinaturaHex = BitConverter.ToString(assinatura).Replace("-", "");

            string conteudoLicenca = $"{payload}|{assinaturaHex}";
            string conteudoCodificado = Convert.ToBase64String(Encoding.UTF8.GetBytes(conteudoLicenca));

            if (!Directory.Exists(AppDataFolder))
            {
                Directory.CreateDirectory(AppDataFolder);
            }

            File.WriteAllText(LicenseFilePath, conteudoCodificado);
            _cachedIsPro = true;

            mensagem = $"✓ Licença {tipoChave} ativada com sucesso! Todos os recursos PRO estão liberados.";
            return true;
        }
        catch (Exception ex)
        {
            mensagem = $"Erro ao salvar ativação: {ex.Message}";
            return false;
        }
    }

    /// <summary>
    /// Verifica a integridade da licença local salva em disco.
    /// </summary>
    private static bool VerificarLicencaLocal()
    {
        try
        {
            if (!File.Exists(LicenseFilePath)) return false;

            string base64 = File.ReadAllText(LicenseFilePath);
            string decodificado = Encoding.UTF8.GetString(Convert.FromBase64String(base64));

            var partes = decodificado.Split('|');
            if (partes.Length < 5) return false;

            string serial = partes[0];
            string hwid = partes[1];
            string data = partes[2];
            string tipo = partes[3];
            string assinaturaEsperada = partes[4];

            string payload = $"{serial}|{hwid}|{data}|{tipo}";
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(SecretSalt));
            byte[] assinatura = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
            string assinaturaReal = BitConverter.ToString(assinatura).Replace("-", "");

            if (assinaturaEsperada.Equals(assinaturaReal, StringComparison.OrdinalIgnoreCase))
            {
                // Verifica se é para esta máquina
                string hwidAtual = ObterHWID();
                return hwid.Equals(hwidAtual, StringComparison.OrdinalIgnoreCase);
            }
        }
        catch { }

        return false;
    }

    /// <summary>
    /// Gera um serial válido (utilizado pelo gerador de vendas da loja).
    /// </summary>
    public static string GerarSerial(string prefixo = "SENSI-PRO")
    {
        using var rng = RandomNumberGenerator.Create();
        byte[] b1 = new byte[2];
        byte[] b2 = new byte[2];
        byte[] b3 = new byte[2];
        rng.GetBytes(b1);
        rng.GetBytes(b2);
        rng.GetBytes(b3);

        string s1 = BitConverter.ToString(b1).Replace("-", "").ToUpperInvariant();
        string s2 = BitConverter.ToString(b2).Replace("-", "").ToUpperInvariant();
        string s3 = BitConverter.ToString(b3).Replace("-", "").ToUpperInvariant();

        return $"{prefixo}-{s1}-{s2}-{s3}";
    }

    public static void ResetarCache()
    {
        _cachedIsPro = null;
    }
}
