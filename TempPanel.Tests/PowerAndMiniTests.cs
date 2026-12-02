using TempPanel.Sensors;
using TempPanel.Services;
using Xunit;

namespace TempPanel.Tests;

/// <summary>v3.1.0 — avisos de cargador desconectado y batería baja.</summary>
public sealed class DischargeAlertTests
{
    private static DischargeAlertService Default(double lowPct = 20) =>
        new DischargeAlertService();

    private static void Enable(DischargeAlertService svc, double lowPct = 20, bool enabled = true) =>
        svc.ApplyOptions(enabled, true, true, lowPct);

    [Fact]
    public void Unplugged_Only_On_Transition_From_Charging()
    {
        var svc = Default();
        Enable(svc);
        Assert.Equal(default, svc.Evaluate(true, 80, true));   // línea base
        Assert.Equal(new DischargeAlertService.Result(true, false), svc.Evaluate(true, 79, false));
        Assert.Equal(default, svc.Evaluate(true, 78, false));  // no se repite
        Assert.Equal(default, svc.Evaluate(true, 78, true));   // vuelve a cargar
        Assert.Equal(new DischargeAlertService.Result(true, false), svc.Evaluate(true, 77, false));
    }

    [Fact]
    public void Low_Battery_Fires_Once_And_Rearms_Above_Threshold_Plus_Five()
    {
        var svc = Default();
        Enable(svc, lowPct: 20);
        Assert.Equal(default, svc.Evaluate(true, 30, true));
        Assert.Equal(new DischargeAlertService.Result(true, false), svc.Evaluate(true, 30, false));
        Assert.Equal(new DischargeAlertService.Result(false, true), svc.Evaluate(true, 19, false));
        Assert.Equal(default, svc.Evaluate(true, 18, false));  // ya avisado
        Assert.Equal(default, svc.Evaluate(true, 26, false));  // rearma por encima de 25
        Assert.Equal(new DischargeAlertService.Result(false, true), svc.Evaluate(true, 20, false));
    }

    [Fact]
    public void Charging_Rearms_Low_Battery()
    {
        var svc = Default();
        Enable(svc);
        svc.Evaluate(true, 30, true);
        svc.Evaluate(true, 30, false);
        Assert.Equal(new DischargeAlertService.Result(false, true), svc.Evaluate(true, 18, false));
        Assert.Equal(default, svc.Evaluate(true, 18, true));   // cargando: rearma
        Assert.Equal(new DischargeAlertService.Result(true, true), svc.Evaluate(true, 17, false));
    }

    [Fact]
    public void Unknown_Charging_State_Does_Not_Change_Baseline_Or_Notify()
    {
        var svc = Default();
        Enable(svc);
        Assert.Equal(default, svc.Evaluate(true, 80, true));
        Assert.Equal(default, svc.Evaluate(true, 79, null));   // desconocido: no inventa
        Assert.Equal(new DischargeAlertService.Result(true, false), svc.Evaluate(true, 78, false));
    }

    [Fact]
    public void First_Reading_Discharging_Is_Baseline_And_Does_Not_Spam()
    {
        var svc = Default();
        Enable(svc);
        Assert.Equal(default, svc.Evaluate(true, 15, false));  // ya estaba descargando
        Assert.Equal(default, svc.Evaluate(true, 14, false));
    }

    [Fact]
    public void Disabled_Service_Does_Not_Notify()
    {
        var svc = Default();
        svc.ApplyOptions(false, true, true, 20);
        Assert.Equal(default, svc.Evaluate(true, 80, true));
        Assert.Equal(default, svc.Evaluate(true, 79, false));
        Assert.Equal(default, svc.Evaluate(true, 10, false));
    }

    [Fact]
    public void No_Battery_Or_Invalid_Percent_Does_Nothing()
    {
        var svc = Default();
        Enable(svc);
        Assert.Equal(default, svc.Evaluate(false, 80, false));
        Assert.Equal(default, svc.Evaluate(true, -1, false));
        Assert.Equal(default, svc.Evaluate(true, 101, false));
        Assert.Equal(default, svc.Evaluate(true, null, false));
    }
}

/// <summary>v3.1.0 — catálogo y formato de los datos de la mini ventana.</summary>
public sealed class MiniMetricsTests
{
    private static Snapshot MakeSnap() => new()
    {
        Cpu = new CpuData
        {
            PackageTemp = 80.0, PackageTempSource = "CPU Package", TotalLoad = 42.5,
            Power = 15.25, ProcessorName = "Test CPU"
        },
        Gpu = new GpuData { Temp = 60.0, Load = 33.0, Name = "Test GPU", TempSource = "GPU Core" },
        FrameRate = new FrameRateData { FramesPerSecond = 60, ProcessName = "Game", Status = "OK" },
        Memory = new MemoryData { PercentUsed = 50.0, UsedMb = 8192, TotalMb = 16384 },
        Battery = new BatteryData
        {
            Present = true, Percent = 79.7, RemainingMinutes = 95, Status = "Descargando",
            Charging = false
        },
        Session = new SessionStats { CpuTempMin = 40.0, CpuTempMax = 70.0 }
    };

    private static AppConfig Cfg() => new() { Unit = "C", CpuWarnTemp = 85, CpuCritTemp = 95 };

    [Fact]
    public void Cpu_Temperature_Uses_Unit_And_One_Decimal()
    {
        var s = MakeSnap();
        Assert.Equal("80.0", MiniMetrics.Value("cpu_temp", s, Cfg()));
        Assert.Equal("°C", MiniMetrics.Unit("cpu_temp", Cfg()));
        Assert.Equal("80.0 °C", MiniMetrics.FullText("cpu_temp", s, Cfg()));
        var f = Cfg(); f.Unit = "F";
        Assert.Equal("176.0", MiniMetrics.Value("cpu_temp", s, f));
        Assert.Equal("°F", MiniMetrics.Unit("cpu_temp", f));
    }

    [Fact]
    public void Missing_Value_Is_Always_Dash()
    {
        var s = MakeSnap();
        s.Cpu.PackageTemp = null;
        Assert.Equal("—", MiniMetrics.Value("cpu_temp", s, Cfg()));
        Assert.Equal("—", MiniMetrics.FullText("cpu_temp", s, Cfg()));
    }

    [Fact]
    public void Battery_Time_Is_Human_Readable()
    {
        var s = MakeSnap();
        Assert.Equal("1 h 35 min", MiniMetrics.Value("battery_time", s, Cfg()));
        s.Battery.RemainingMinutes = 45;
        Assert.Equal("45 min", MiniMetrics.Value("battery_time", s, Cfg()));
        s.Battery.RemainingMinutes = null;
        Assert.Equal("—", MiniMetrics.Value("battery_time", s, Cfg()));
    }

    [Fact]
    public void Fps_Uses_Real_Frame_Rate_And_Reports_Process()
    {
        var s = MakeSnap();
        Assert.Equal("60", MiniMetrics.Value("fps", s, Cfg()));
        Assert.Equal("FPS", MiniMetrics.Unit("fps", Cfg()));
        Assert.Equal("60 FPS", MiniMetrics.FullText("fps", s, Cfg()));
        Assert.Equal("Proceso: Game", MiniMetrics.Note("fps", s, Cfg()));
        s.FrameRate.FramesPerSecond = null;
        Assert.Equal("—", MiniMetrics.Value("fps", s, Cfg()));
    }

    [Fact]
    public void Session_Shows_Range_And_Ram_Can_Fall_Back_To_Used_Over_Total()
    {
        var s = MakeSnap();
        Assert.Equal("40.0–70.0", MiniMetrics.Value("session", s, Cfg()));
        Assert.Equal("°C", MiniMetrics.Unit("session", Cfg()));
        s.Memory.PercentUsed = null;
        Assert.Equal("50.0", MiniMetrics.Value("ram", s, Cfg()));
        Assert.Equal("%", MiniMetrics.Unit("ram", Cfg()));
    }

    [Fact]
    public void Colors_Follow_Temperature_And_Battery_Thresholds()
    {
        var s = MakeSnap();
        Assert.Equal("#22D3EE", MiniMetrics.ColorFor("cpu_temp", s, Cfg())); // 80 < 85: normal
        s.Cpu.PackageTemp = 86; Assert.Equal("#FBBF24", MiniMetrics.ColorFor("cpu_temp", s, Cfg()));
        s.Cpu.PackageTemp = 96; Assert.Equal("#F87171", MiniMetrics.ColorFor("cpu_temp", s, Cfg()));
        s.Battery.Percent = 10; Assert.Equal("#F87171", MiniMetrics.ColorFor("battery", s, Cfg()));
        s.Battery.Percent = 25; Assert.Equal("#FBBF24", MiniMetrics.ColorFor("battery", s, Cfg()));
        s.Battery.Percent = 80; Assert.Equal("#34D399", MiniMetrics.ColorFor("battery", s, Cfg()));
    }

    [Fact]
    public void Unknown_Key_Is_Safe()
    {
        var s = MakeSnap();
        Assert.Equal("—", MiniMetrics.Value("does_not_exist", s, Cfg()));
        Assert.Null(MiniMetrics.Find("does_not_exist"));
        Assert.NotNull(MiniMetrics.Find("CPU_TEMP"));
    }
}

/// <summary>v3.1.0 — configuración de la mini ventana y avisos nuevos.</summary>
public sealed class MiniLayoutConfigTests
{
    [Fact]
    public void Defaults_Are_Safe()
    {
        var cfg = new AppConfig();
        Assert.Equal("cpu_temp", cfg.MiniPrimary);
        Assert.Equal("cpu_load,fps", cfg.MiniSecondary);
        Assert.Equal(AppConfig.CurrentSchema, cfg.ConfigSchema);
        Assert.True(cfg.DischargeAlertEnabled);
        Assert.True(cfg.LowBatteryAlertEnabled);
        Assert.Equal(20, cfg.LowBatteryThreshold);
    }

    [Fact]
    public void Migration_Adds_Fps_To_The_Previous_Default_Layout()
    {
        var cfg = new AppConfig { MiniSecondary = "cpu_load,battery" };
        cfg.MigrateSettings(3);
        Assert.Equal("cpu_load,fps", cfg.MiniSecondary);
        Assert.Equal(AppConfig.CurrentSchema, cfg.ConfigSchema);
    }

    [Fact]
    public void Migration_Preserves_A_Custom_Mini_Layout()
    {
        var cfg = new AppConfig { MiniPrimary = "gpu_temp", MiniSecondary = "battery,ram" };
        cfg.MigrateSettings(3);
        Assert.Equal("gpu_temp", cfg.MiniPrimary);
        Assert.Equal("battery,ram", cfg.MiniSecondary);
    }

    [Fact]
    public void Normalize_Drops_Unknown_Duplicates_And_Primary()
    {
        var cfg = new AppConfig
        {
            MiniPrimary = "battery",
            MiniSecondary = "battery,cpu_temp,ram,ram,gpu_temp,nope,cpu_power"
        };
        cfg.Normalize();
        Assert.Equal("battery", cfg.MiniPrimary);
        Assert.Equal("cpu_temp,ram,gpu_temp,cpu_power", cfg.MiniSecondary);
    }

    [Fact]
    public void Normalize_Rejects_Unknown_Primary_And_Fills_Empty_Secondary()
    {
        var cfg = new AppConfig { MiniPrimary = "nope", MiniSecondary = "nope" };
        cfg.Normalize();
        Assert.Equal("cpu_temp", cfg.MiniPrimary);
        Assert.Equal("cpu_load,cpu_power", cfg.MiniSecondary);
    }

    [Fact]
    public void Low_Battery_Threshold_Is_Clamped()
    {
        var cfg = new AppConfig { LowBatteryThreshold = -10 };
        cfg.Normalize();
        Assert.Equal(5, cfg.LowBatteryThreshold);
        cfg.LowBatteryThreshold = 90;
        cfg.Normalize();
        Assert.Equal(40, cfg.LowBatteryThreshold);
    }

    [Fact]
    public void ResetToDefaults_Restores_New_Values()
    {
        var cfg = new AppConfig
        {
            MiniPrimary = "gpu_temp", MiniSecondary = "ram",
            DischargeAlertEnabled = false, LowBatteryAlertEnabled = false, LowBatteryThreshold = 8
        };
        cfg.ResetToDefaults();
        Assert.Equal("cpu_temp", cfg.MiniPrimary);
        Assert.Equal("cpu_load,fps", cfg.MiniSecondary);
        Assert.True(cfg.DischargeAlertEnabled);
        Assert.True(cfg.LowBatteryAlertEnabled);
        Assert.Equal(20, cfg.LowBatteryThreshold);
    }
}
