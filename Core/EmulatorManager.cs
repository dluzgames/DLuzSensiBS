using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace DLuzSensiBS.Core;

public sealed class EmulatorTarget
{
    public string Name { get; set; } = "";
    public string HostPort { get; set; } = "";
    public string Icon { get; set; } = "Games24";
    public bool IsOnline { get; set; }
}

public sealed class EmulatorManager
{
    private readonly string _adbPath;

    public static readonly List<EmulatorTarget> EmuladoresConhecidos = new List<EmulatorTarget>
    {
        new EmulatorTarget { Name = "BlueStacks 5 / MSI (5555)", HostPort = "127.0.0.1:5555", Icon = "Games24" },
        new EmulatorTarget { Name = "BlueStacks Instância 2 (5556)", HostPort = "127.0.0.1:5556", Icon = "Games24" },
        new EmulatorTarget { Name = "BlueStacks Instância 3 (5557)", HostPort = "127.0.0.1:5557", Icon = "Games24" },
        new EmulatorTarget { Name = "MuMu Player 12 (16384 / 7555)", HostPort = "127.0.0.1:16384", Icon = "Desktop24" },
        new EmulatorTarget { Name = "LDPlayer (5555)", HostPort = "127.0.0.1:5555", Icon = "Flash24" },
        new EmulatorTarget { Name = "LDPlayer 2 (5557)", HostPort = "127.0.0.1:5557", Icon = "Flash24" },
        new EmulatorTarget { Name = "NoxPlayer (62001)", HostPort = "127.0.0.1:62001", Icon = "Tv24" },
        new EmulatorTarget { Name = "MEmu Play (21503)", HostPort = "127.0.0.1:21503", Icon = "Games24" },
    };

    public static readonly string[] PortasFrequentes = new[]
    {
        "127.0.0.1:5555", "127.0.0.1:5556", "127.0.0.1:5557", "127.0.0.1:5558", "127.0.0.1:5559",
        "127.0.0.1:5565", "127.0.0.1:5575", "127.0.0.1:5585", "127.0.0.1:5595", "127.0.0.1:7555",
        "127.0.0.1:16384", "127.0.0.1:62001", "127.0.0.1:21503", "127.0.0.1:58526"
    };

    public EmulatorManager(string adbPath)
    {
        _adbPath = adbPath;
    }

    public async Task<List<string>> EscanearTodasPortasAsync()
    {
        // 1. Limpa dispositivos offline que travam o ADB
        var (ok, stdout, _) = await ExecutarAdbAsync("devices");
        if (ok && !string.IsNullOrWhiteSpace(stdout) && stdout.Contains("offline"))
        {
            var lines = stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var l in lines)
            {
                if (l.Contains("offline"))
                {
                    var parts = l.Split(new[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length > 0 && parts[0].Contains(":"))
                    {
                        await ExecutarAdbAsync("disconnect " + parts[0]);
                    }
                }
            }
        }

        // 2. Conecta nas portas conhecidas de instâncias do BlueStacks / LDPlayer / MuMu
        foreach (var hp in PortasFrequentes)
        {
            await ConectarEmuladorAsync(hp);
        }

        return await ListarDispositivosOnlineAsync();
    }

    public async Task<List<string>> ListarDispositivosOnlineAsync()
    {
        var (ok, stdout, _) = await ExecutarAdbAsync("devices");
        var lista = new List<string>();
        if (!ok || string.IsNullOrWhiteSpace(stdout)) return lista;

        var lines = stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var line in lines)
        {
            if (line.StartsWith("List of", StringComparison.OrdinalIgnoreCase)) continue;
            var parts = line.Split(new[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && parts[1] == "device")
            {
                lista.Add(parts[0]);
            }
        }
        return lista;
    }

    public async Task<(bool ok, string msg)> ConectarEmuladorAsync(string hostPort)
    {
        var (ok, stdout, stderr) = await ExecutarAdbAsync("connect " + hostPort);
        if (stdout.Contains("connected", StringComparison.OrdinalIgnoreCase) || stdout.Contains("already", StringComparison.OrdinalIgnoreCase))
        {
            return (true, "Conectado com sucesso a " + hostPort);
        }
        return (false, string.IsNullOrWhiteSpace(stderr) ? stdout : stderr);
    }

    public async Task<(int width, int height)> DetectarResolucaoAsync(string? serial)
    {
        string s = string.IsNullOrWhiteSpace(serial) ? "" : ("-s " + serial + " ");
        var (ok, stdout, _) = await ExecutarAdbAsync(s + "shell wm size");
        if (ok && !string.IsNullOrWhiteSpace(stdout))
        {
            var parts = stdout.Trim().Split(' ');
            var resStr = parts.LastOrDefault()?.Trim();
            if (!string.IsNullOrEmpty(resStr) && resStr.Contains('x'))
            {
                var nums = resStr.Split('x');
                if (nums.Length == 2 && int.TryParse(nums[0], out int w) && int.TryParse(nums[1], out int h))
                {
                    if (h > w) (w, h) = (h, w);
                    return (w, h);
                }
            }
        }
        return (1920, 1080);
    }

    public async Task OtimizarToque1000HzAsync(string? serial)
    {
        string s = string.IsNullOrWhiteSpace(serial) ? "" : ("-s " + serial + " ");
        await ExecutarAdbAsync(s + "shell settings put system pointer_speed 7");
        await ExecutarAdbAsync(s + "shell settings put secure long_press_timeout 200");
        await ExecutarAdbAsync(s + "shell settings put system touch_exploration_enabled 0");
        await ExecutarAdbAsync(s + "shell setprop debug.touch.frequency 1000");
    }

    public async Task RestaurarToquePadraoAsync(string? serial)
    {
        string s = string.IsNullOrWhiteSpace(serial) ? "" : ("-s " + serial + " ");
        await ExecutarAdbAsync(s + "shell settings put system pointer_speed 0");
        await ExecutarAdbAsync(s + "shell settings put secure long_press_timeout 400");
        await ExecutarAdbAsync(s + "shell settings put system touch_exploration_enabled 0");
        await ExecutarAdbAsync(s + "shell setprop debug.touch.frequency 60");
    }

    public async Task AjustarPointerSpeedAsync(string? serial, int speed)
    {
        string s = string.IsNullOrWhiteSpace(serial) ? "" : ("-s " + serial + " ");
        await ExecutarAdbAsync(s + "shell settings put system pointer_speed " + speed);
    }

    public async Task GirarTelaAsync(string? serial, int degrees)
    {
        string s = string.IsNullOrWhiteSpace(serial) ? "" : ("-s " + serial + " ");
        int rotationVal = (degrees / 90) % 4;
        await ExecutarAdbAsync(s + "shell settings put system accelerometer_rotation 0");
        await ExecutarAdbAsync(s + "shell settings put system user_rotation " + rotationVal);
    }

    public async Task<(bool ok, string stdout, string stderr)> ExecutarAdbAsync(string arguments)
    {
        return await Task.Run(() =>
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = _adbPath,
                    Arguments = arguments,
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                using var proc = Process.Start(psi);
                if (proc == null) return (false, "", "Não foi possível iniciar o ADB.");

                string stdout = proc.StandardOutput.ReadToEnd();
                string stderr = proc.StandardError.ReadToEnd();
                proc.WaitForExit(5000);

                return (proc.ExitCode == 0, stdout.Trim(), stderr.Trim());
            }
            catch (Exception ex)
            {
                return (false, "", ex.Message);
            }
        });
    }
}
