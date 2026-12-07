using System;
using System.Collections.Generic;
using Xunit;

namespace FanControl.Mechrevo14x;

public sealed class BoostTests
{
    [Theory]
    [InlineData(null, "Toggle")]
    [InlineData("toggle", "Toggle")]
    [InlineData("--status", "Status")]
    [InlineData("on", "On")]
    [InlineData("--off", "Off")]
    [InlineData("--help", "Help")]
    [InlineData("invalid", "Invalid")]
    public void ParsesModes(string? input, string command)
    {
        Assert.Equal(command, BoostController.Parse(input == null ? Array.Empty<string>() : new[] { input }).ToString());
    }

    [Fact]
    public void StatusDoesNotWrite()
    {
        var ec = new MockEc(0xA3);
        var controller = ec.Connect();
        controller.Execute(BoostCommand.Status);
        Assert.False(controller.ReadStatus().Requested);
        Assert.Empty(ec.Writes);
    }

    [Fact]
    public void ToggleOnlyChangesTheBoostBitAndDoesNotReapplyBalancedMode()
    {
        var ec = new MockEc(0xA3);
        var controller = ec.Connect();
        controller.Execute(BoostCommand.Toggle);
        Assert.True(controller.ReadStatus().Active);
        controller.Execute(BoostCommand.Toggle);
        Assert.False(controller.ReadStatus().Active);
        Assert.Equal(new byte[] { 0xE3, 0xA3 }, ec.Writes);
    }

    [Fact]
    public void OnAndOffAreIdempotent()
    {
        var ec = new MockEc(0);
        var controller = ec.Connect();
        controller.Execute(BoostCommand.Off);
        controller.Execute(BoostCommand.On);
        controller.Execute(BoostCommand.On);
        controller.Execute(BoostCommand.Off);
        controller.Execute(BoostCommand.Off);
        Assert.Equal(new byte[] { 0x40, 0x00 }, ec.Writes);
    }

    [Fact]
    public void ActiveProtectionPreventsEnabling()
    {
        var ec = new MockEc(0) { Protection = 8 };
        Assert.Throws<InvalidOperationException>(() => ec.Connect().Execute(BoostCommand.On));
        Assert.Empty(ec.Writes);
    }

    [Fact]
    public void ProtectionDoesNotBlockClearingBoost()
    {
        var ec = new MockEc(0x50) { Protection = 8 };
        ec.Connect().Execute(BoostCommand.Off);
        Assert.Equal(new byte[] { 0x10 }, ec.Writes);
    }

    [Fact]
    public void UnconfirmedEnableIsRolledBack()
    {
        var ec = new MockEc(0x10) { ReportBoost = false };
        var controller = ec.Connect();
        Assert.Throws<InvalidOperationException>(() => controller.Execute(BoostCommand.On));
        Assert.False(controller.ReadStatus().Requested);
        Assert.Equal(new byte[] { 0x50, 0x10 }, ec.Writes);
    }

    [Fact]
    public void MissingOffAcknowledgementReportsFailureWithoutChangingProfile()
    {
        var ec = new MockEc(0xE0) { ForceActive = true };
        var controller = ec.Connect();
        Assert.Throws<InvalidOperationException>(() => controller.Execute(BoostCommand.Off));
        Assert.Equal(new byte[] { 0xA0 }, ec.Writes);
    }

    private sealed class MockEc
    {
        private byte mode;
        internal bool ReportBoost { get; set; } = true;
        internal bool ForceActive { get; set; }
        internal byte Protection { get; set; }
        internal List<byte> Writes { get; } = new();

        internal MockEc(byte mode) => this.mode = mode;

        internal BoostController Connect() => new(address => address switch
        {
            BoostController.ModeRegister => mode,
            BoostController.StatusRegister => (byte)(ForceActive || (ReportBoost && (mode & BoostController.BoostMask) != 0)
                ? BoostController.StatusMask : 0),
            BoostController.ProtectionRegister => Protection,
            _ => throw new ArgumentOutOfRangeException(nameof(address))
        }, value =>
        {
            Writes.Add(value);
            mode = value;
        }, () => { });
    }
}
