using System;
using System.Diagnostics;
using FanControl.Plugins;

namespace FanControl.Mechrevo14x;

public sealed class Mechrevo14xPlugin : IPlugin2
{
    private readonly object sync = new();
    private readonly Func<IFanRpmSource?> openSource;
    private readonly Func<IBoostTransport?>? openBoost;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Action<string> log;
    private readonly RpmSensor main = new("fancontrol.mechrevo14x.wujie14xa.main", "无界 14X 主风扇");
    private readonly RpmSensor second = new("fancontrol.mechrevo14x.wujie14xa.second", "无界 14X 第二风扇");
    private IFanRpmSource? source;
    private IPluginSensorsContainer? container;
    private BoostPulseSensor? boost;
    private string? lastError;

    public Mechrevo14xPlugin(IPluginLogger logger)
        : this(() => SupportedHardware.CreateRpmSource(logger.Log), logger.Log,
            () => OemBoostTransport.SupportsWrites() ? new OemBoostTransport() : null) { }

    internal Mechrevo14xPlugin(Func<IFanRpmSource?> openSource, Action<string> log, Func<IBoostTransport?>? openBoost = null)
    {
        this.openSource = openSource;
        this.log = log;
        this.openBoost = openBoost;
    }

    public string Name => "MECHREVO Wujie 14X";

    public void Initialize()
    {
        lock (sync)
        {
            CloseCore();
            source = openSource();
            if (source != null && openBoost != null)
            {
                try
                {
                    IBoostTransport? transport = openBoost();
                    if (transport != null)
                        boost = new BoostPulseSensor(main.Id, transport, () => clock.ElapsedMilliseconds, log);
                }
                catch (Exception ex)
                {
                    log("MECHREVO boost: unable to verify firmware: " + ex.Message);
                }
            }
        }
    }

    public void Load(IPluginSensorsContainer sensorContainer)
    {
        lock (sync)
        {
            if (source == null || ReferenceEquals(container, sensorContainer))
                return;

            RemoveSensors();
            container = sensorContainer;
            container.FanSensors.Add(main);
            container.FanSensors.Add(second);
            if (boost != null)
                container.ControlSensors.Add(boost);
        }
    }

    public void Update()
    {
        lock (sync)
        {
            if (source == null || container == null)
                return;

            FanRpmSample sample = source.Read();
            boost?.Update();
            main.Set(sample.Main);
            second.Set(sample.Second);

            if (sample.Error != lastError)
            {
                if (sample.Error != null)
                    log("MECHREVO RPM: " + sample.Error);
                else if (lastError != null)
                    log("MECHREVO RPM: telemetry recovered.");
                lastError = sample.Error;
            }
        }
    }

    public void Close()
    {
        lock (sync)
            CloseCore();
    }

    private void CloseCore()
    {
        RemoveSensors();
        boost?.Reset();
        boost = null;
        source = null;
        lastError = null;
        main.Set(null);
        second.Set(null);
    }

    private void RemoveSensors()
    {
        if (container == null)
            return;

        container.FanSensors.Remove(main);
        container.FanSensors.Remove(second);
        if (boost != null)
            container.ControlSensors.Remove(boost);
        container = null;
    }

    private sealed class RpmSensor : IPluginSensor
    {
        private readonly object sync = new();
        private float? value;

        internal RpmSensor(string id, string name)
        {
            Id = id;
            Name = name;
        }

        public string Id { get; }
        public string Name { get; }
        public float? Value
        {
            get { lock (sync) return value; }
        }

        internal void Set(int? rpm)
        {
            lock (sync)
                value = rpm;
        }

        // Fan Control calls IPlugin2.Update once for both sensors.
        public void Update() { }
    }
}
