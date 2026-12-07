using System;
using System.Collections.Generic;
using Xunit;

namespace FanControl.Mechrevo14x.Tests;

public sealed class BoostPulseTests
{
    [Theory]
    [InlineData(10, 10)]
    [InlineData(25, 25)]
    [InlineData(50, 50)]
    [InlineData(75, 75)]
    [InlineData(95, 95)]
    [InlineData(100, 100)]
    public void BoostTimeTracksRequestedPercentage(int percentage, int activeSlots)
    {
        var hardware = new MockBoost();
        var control = hardware.CreateSensor();
        int observed = 0;
        control.Set(percentage);
        for (int slot = 0; slot < 100; slot++)
        {
            hardware.Time = slot * BoostPulseSensor.SlotMilliseconds;
            control.Update();
            if (hardware.Active)
                observed++;
        }

        Assert.Equal(activeSlots, observed);
        for (int i = 1; i < hardware.Writes.Count; i++)
            Assert.True(hardware.Writes[i].Time - hardware.Writes[i - 1].Time >= BoostPulseSensor.SlotMilliseconds);
    }

    [Fact]
    public void NoStartupWriteAndZeroClearsOnlyOwnedBoost()
    {
        var hardware = new MockBoost();
        var control = hardware.CreateSensor();
        control.Update();
        control.Set(0);
        control.Reset();
        Assert.Empty(hardware.Writes);
        control.Set(100);
        control.Update();
        Assert.True(hardware.Active);
        hardware.Time = 1000;
        control.Set(0);
        Assert.False(hardware.Active);

        control.Set(100);
        control.Update();
        Assert.Equal(2, hardware.Writes.Count);
        hardware.Time = 7000;
        control.Update();
        Assert.True(hardware.Active);
        Assert.Equal(new byte[] { 0x40, 0x00, 0x40 }, hardware.Writes.ConvertAll(w => w.Mode));
    }

    [Fact]
    public void ResetDoesNotClearBoostEnabledByOtherSoftware()
    {
        var hardware = new MockBoost { Mode = 0x40 };
        var control = hardware.CreateSensor();
        control.Set(100);
        control.Update();
        Assert.Null(control.Value);
        control.Reset();
        Assert.True(hardware.Active);
        Assert.Empty(hardware.Writes);
    }

    [Fact]
    public void ReturnFromPausedUpdatesClearsAndLatchesUntilReset()
    {
        var hardware = new MockBoost();
        var control = hardware.CreateSensor();
        control.Set(100);
        control.Update();
        hardware.Time = 13000;
        control.Update();
        Assert.False(hardware.Active);
        Assert.Null(control.Value);

        hardware.Time = 20000;
        control.Set(100);
        control.Update();
        Assert.False(hardware.Active);
        control.Reset();
        control.Set(100);
        control.Update();
        Assert.True(hardware.Active);
    }

    [Fact]
    public void FirmwareModeChangeClearsOwnedBoostWithoutReapplyingAnyProfile()
    {
        var hardware = new MockBoost();
        var control = hardware.CreateSensor();
        control.Set(100);
        control.Update();
        hardware.Mode = 0x50;
        hardware.Time = 6000;
        control.Update();
        Assert.Null(control.Value);
        Assert.Equal((byte)0x10, hardware.Mode);
        Assert.Equal(new byte[] { 0x40, 0x10 }, hardware.Writes.ConvertAll(w => w.Mode));
    }

    [Fact]
    public void IncompleteCleanupIsRetriedAtNextSlot()
    {
        var hardware = new MockBoost();
        var control = hardware.CreateSensor();
        control.Set(100);
        control.Update();
        hardware.FailWrites = true;
        control.Reset();
        Assert.True(hardware.Active);
        Assert.Null(control.Value);

        hardware.FailWrites = false;
        hardware.Time = 6000;
        control.Update();
        Assert.False(hardware.Active);
        Assert.Equal(new byte[] { 0x40, 0x00 }, hardware.Writes.ConvertAll(w => w.Mode));
    }

    private sealed class MockBoost : IBoostTransport
    {
        internal long Time { get; set; }
        internal byte Mode { get; set; }
        internal bool FailWrites { get; set; }
        internal List<(long Time, byte Mode)> Writes { get; } = new();
        internal bool Active => (Mode & BoostController.BoostMask) != 0;

        internal BoostPulseSensor CreateSensor() => new("main", this, () => Time, _ => { });

        public T Use<T>(Func<BoostController, T> operation) => operation(new BoostController(
            address => address switch
            {
                BoostController.ModeRegister => Mode,
                BoostController.StatusRegister => (byte)(Active ? BoostController.StatusMask : 0),
                BoostController.ProtectionRegister => 0,
                _ => throw new ArgumentOutOfRangeException(nameof(address))
            },
            value =>
            {
                if (FailWrites)
                    throw new InvalidOperationException("Mock write error.");
                Writes.Add((Time, value));
                Mode = value;
            }, () => { }));
    }
}
