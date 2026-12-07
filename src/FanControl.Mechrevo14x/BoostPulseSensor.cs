using System;
using FanControl.Plugins;

namespace FanControl.Mechrevo14x;

internal sealed class BoostPulseSensor : IPluginControlSensor2
{
    internal const long SlotMilliseconds = 6000;
    private const long LostUpdateMilliseconds = 2 * SlotMilliseconds;
    private const byte ProfileMask = 0xB0;
    private readonly object sync = new();
    private readonly IBoostTransport transport;
    private readonly Func<long> clock;
    private readonly Action<string> log;

    private double credit = 50;
    private float requested;
    private long nextSlot;
    private long? lastUpdate;
    private byte? baselineProfile;
    private bool ownsBoost;
    private bool faulted;

    internal BoostPulseSensor(string pairedId, IBoostTransport transport, Func<long> clock, Action<string> log)
    {
        PairedFanSensorId = pairedId;
        this.transport = transport;
        this.clock = clock;
        this.log = log;
    }

    public string Id => "fancontrol.mechrevo14x.wujie14xa.boost-duty";
    public string Name => "无界 14X 双风扇强冷占空比";
    public string PairedFanSensorId { get; }

    public float? Value
    {
        get { lock (sync) return faulted ? (float?)null : requested; }
    }

    public void Set(float value)
    {
        lock (sync)
        {
            requested = float.IsNaN(value) || float.IsInfinity(value) ? 0 : Math.Max(0, Math.Min(100, value));
            long now = clock();
            if (requested == 0 && (!faulted || now >= nextSlot))
                ClearDemand(now);
        }
    }

    public void Update()
    {
        lock (sync)
        {
            long now = clock();
            if (faulted)
            {
                if (ownsBoost && now >= nextSlot)
                    ClearDemand(now);
                return;
            }

            if (requested == 0)
                return;

            if (lastUpdate.HasValue && now - lastUpdate.Value >= LostUpdateMilliseconds)
            {
                Fail("Fan Control updates paused. Re-enable this control to resume.", now);
                return;
            }
            lastUpdate = now;

            if (now < nextSlot)
                return;

            // Error diffusion carries the unserved portion into future slots. Missed
            // slots are skipped so a delayed update cannot replay a burst of writes.
            nextSlot = now + SlotMilliseconds;
            credit += requested;
            bool wantBoost = credit >= 100;
            if (wantBoost)
                credit -= 100;

            try
            {
                transport.Use(controller =>
                {
                    var state = controller.ReadStatus();
                    byte profile = (byte)(state.Mode & ProfileMask);
                    if (baselineProfile.HasValue && baselineProfile.Value != profile)
                        throw new InvalidOperationException("The OEM fan profile changed.");
                    baselineProfile = profile;

                    if (state.Requested != ownsBoost || state.Active != ownsBoost)
                    {
                        if (!state.Requested)
                            ownsBoost = false;
                        throw new InvalidOperationException("The EC boost state changed outside the plugin.");
                    }

                    if (wantBoost && !ownsBoost)
                    {
                        // Track the attempted write too, in case acknowledgement fails.
                        ownsBoost = true;
                        controller.Execute(BoostCommand.On);
                    }
                    else if (!wantBoost && ownsBoost)
                    {
                        controller.Execute(BoostCommand.Off);
                        ownsBoost = false;
                    }

                    return true;
                });
            }
            catch (Exception ex)
            {
                Fail(ex.Message, now);
            }
        }
    }

    public void Reset()
    {
        lock (sync)
        {
            requested = 0;
            faulted = false;
            ClearDemand(clock());
        }
    }

    private void Fail(string reason, long now)
    {
        faulted = true;
        log("MECHREVO boost: " + reason);
        ClearDemand(now);
    }

    private void ClearDemand(long now)
    {
        credit = 50;
        lastUpdate = null;
        baselineProfile = null;
        if (!ownsBoost)
            return;

        nextSlot = now + SlotMilliseconds;
        try
        {
            transport.Use(controller => controller.Execute(BoostCommand.Off));
            ownsBoost = false;
        }
        catch (Exception ex)
        {
            if (!faulted)
                log("MECHREVO boost: could not confirm cleanup: " + ex.Message);
            else
                log("MECHREVO boost: boost off is unconfirmed: " + ex.Message);
            faulted = true;
        }
    }
}
