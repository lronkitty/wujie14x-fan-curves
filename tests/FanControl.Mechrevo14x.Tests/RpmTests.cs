using System;
using System.Collections.Generic;
using FanControl.Plugins;
using Xunit;

namespace FanControl.Mechrevo14x.Tests;

public sealed class RpmTests
{
    [Fact]
    public void ReadsBothFansWithTheirOwnByteOrder()
    {
        var addresses = new List<int>();
        var bytes = new Dictionary<int, byte> { [0x0464] = 0x0B, [0x0465] = 0xB8, [0x046C] = 0x0C, [0x046B] = 0x80 };
        var sample = RpmReader.Read(address =>
        {
            addresses.Add(address);
            return bytes[address];
        });

        Assert.Equal(3000, sample.Main);
        Assert.Equal(3200, sample.Second);
        Assert.Null(sample.Error);
        Assert.Equal(new[] { 0x0464, 0x0465, 0x0464, 0x046C, 0x046B, 0x046C }, addresses);
    }

    [Fact]
    public void RetriesDuringRolloverAndPreservesRealZero()
    {
        var bytes = new Queue<byte>(new byte[] { 0x0A, 0xFF, 0x0B, 0x0B, 0x01, 0x0B, 0, 0, 0 });
        var sample = RpmReader.Read(_ => bytes.Dequeue());

        Assert.Equal(2817, sample.Main);
        Assert.Equal(0, sample.Second);
        Assert.Empty(bytes);
    }

    [Fact]
    public void ReportsUnavailableWhenBothHighByteChecksFail()
    {
        var bytes = new Queue<byte>(new byte[] { 1, 0xff, 2, 2, 0xff, 3, 0, 0, 0 });
        var sample = RpmReader.Read(_ => bytes.Dequeue());

        Assert.Null(sample.Main);
        Assert.Equal(0, sample.Second);
        Assert.NotNull(sample.Error);
        Assert.Empty(bytes);
    }

    [Fact]
    public void MissingByteDoesNotFabricateZeroOrHideTheOtherFan()
    {
        var sample = RpmReader.Read(address => address switch
        {
            0x0464 => 1,
            0x0465 => null,
            _ => 0
        });

        Assert.Null(sample.Main);
        Assert.Equal(0, sample.Second);
        Assert.NotNull(sample.Error);
    }

    [Theory]
    [InlineData("MECHREVO", "WUJIE14XA", "WUJIE14-GX4HRXL", "AMD Ryzen 7 8845HS w/ Radeon 780M Graphics", true)]
    [InlineData("Mechrevo", " WUJIE14XA ", "WUJIE14-GX4HRXL", "AMD Ryzen 7 8845HS", true)]
    [InlineData("MECHREVO", "WUJIE14XA", "WUJIE14-GX4HRXL", "AMD Ryzen 7 8745HS", false)]
    [InlineData("MECHREVO", "WUJIE14XA", "another board", "AMD Ryzen 7 8845HS", false)]
    [InlineData("XMG", "WUJIE14XA", "WUJIE14-GX4HRXL", "AMD Ryzen 7 8845HS", false)]
    [InlineData("MECHREVO", "WUJIE15XA", "WUJIE14-GX4HRXL", "AMD Ryzen 7 8845HS", false)]
    [InlineData(null, null, null, null, false)]
    public void MatchesOnlyTheReviewedHardware(string? vendor, string? model, string? board, string? cpu, bool expected)
    {
        Assert.Equal(expected, SupportedHardware.Matches(vendor, model, board, cpu));
    }

    [Fact]
    public void PluginSupportsRepeatedLifecycleWithoutControlRegistration()
    {
        var source = new MockSource { Sample = new FanRpmSample(2200, 3100) };
        var plugin = new Mechrevo14xPlugin(() => source, _ => { });
        var first = new SensorContainer();
        var second = new SensorContainer();

        plugin.Update();
        plugin.Initialize();
        plugin.Update();
        Assert.Equal(0, source.ReadCount);
        plugin.Load(first);
        plugin.Load(first);
        Assert.Equal(2, first.FanSensors.Count);
        Assert.Empty(first.ControlSensors);
        Assert.NotEqual(first.FanSensors[0].Id, first.FanSensors[1].Id);
        Assert.Null(first.FanSensors[0].Value);
        plugin.Update();
        Assert.Equal(1, source.ReadCount);
        Assert.Equal(2200f, first.FanSensors[0].Value);
        Assert.Equal(3100f, first.FanSensors[1].Value);

        IPluginSensor previousSensor = first.FanSensors[0];
        plugin.Close();
        plugin.Close();
        plugin.Update();
        Assert.Empty(first.FanSensors);
        Assert.Null(previousSensor.Value);
        Assert.Equal(1, source.ReadCount);

        plugin.Initialize();
        plugin.Load(second);
        Assert.Equal(2, second.FanSensors.Count);
        Assert.Empty(second.ControlSensors);
        Assert.Equal(previousSensor.Id, second.FanSensors[0].Id);
        plugin.Close();
    }

    [Fact]
    public void PluginClearsStaleDataAndLogsOnlyStateChanges()
    {
        var log = new List<string>();
        var source = new MockSource { Sample = new FanRpmSample(2200, 3100) };
        var plugin = new Mechrevo14xPlugin(() => source, log.Add);
        var sensors = new SensorContainer();
        plugin.Initialize();
        plugin.Load(sensors);
        plugin.Update();

        source.Sample = new FanRpmSample(null, 3200, "mock failure");
        plugin.Update();
        plugin.Update();
        Assert.Null(sensors.FanSensors[0].Value);
        Assert.Equal(3200f, sensors.FanSensors[1].Value);
        Assert.Single(log);

        source.Sample = new FanRpmSample(0, 0);
        plugin.Update();
        Assert.Equal(0f, sensors.FanSensors[0].Value);
        Assert.Equal(2, log.Count);
    }

    [Fact]
    public void UnavailableBackendRegistersNothing()
    {
        var plugin = new Mechrevo14xPlugin(() => null, _ => { });
        var sensors = new SensorContainer();
        plugin.Initialize();
        plugin.Load(sensors);
        plugin.Update();
        Assert.Empty(sensors.FanSensors);
        Assert.Empty(sensors.ControlSensors);
    }

    [Fact]
    public void PluginRegistersOnePairedControlWithoutTouchingBoostAtStartup()
    {
        var source = new MockSource { Sample = new FanRpmSample(2200, 3100) };
        var transport = new IdleBoost();
        var plugin = new Mechrevo14xPlugin(() => source, _ => { }, () => transport);
        var sensors = new SensorContainer();
        plugin.Initialize();
        plugin.Load(sensors);
        plugin.Update();
        Assert.Equal(2, sensors.FanSensors.Count);
        var control = Assert.IsAssignableFrom<IPluginControlSensor2>(Assert.Single(sensors.ControlSensors));
        Assert.Equal(sensors.FanSensors[0].Id, control.PairedFanSensorId);

        plugin.Close();
        Assert.Empty(sensors.ControlSensors);
        Assert.Equal(0, transport.UseCount);
    }

    private sealed class IdleBoost : IBoostTransport
    {
        internal int UseCount { get; private set; }

        public T Use<T>(Func<BoostController, T> operation)
        {
            UseCount++;
            throw new InvalidOperationException("The idle plugin should not access boost.");
        }
    }

    private sealed class MockSource : IFanRpmSource
    {
        public FanRpmSample Sample { get; set; }
        public int ReadCount { get; private set; }

        public FanRpmSample Read()
        {
            ReadCount++;
            return Sample;
        }
    }

    private sealed class SensorContainer : IPluginSensorsContainer
    {
        public List<IPluginControlSensor> ControlSensors { get; } = new();
        public List<IPluginSensor> FanSensors { get; } = new();
        public List<IPluginSensor> TempSensors { get; } = new();
    }
}
