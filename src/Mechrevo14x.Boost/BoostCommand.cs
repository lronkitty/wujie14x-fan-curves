using System;

namespace FanControl.Mechrevo14x;

internal enum BoostCommand { Toggle, Status, On, Off, Help, Invalid }

internal sealed class BoostController
{
    internal const int ModeRegister = 0x0751;
    internal const int StatusRegister = 0x0768;
    internal const int ProtectionRegister = 0x07A5;
    internal const byte BoostMask = 0x40;
    internal const byte StatusMask = 0x04;
    private const byte ProtectionMask = 0x08;
    private const byte ModeBits = 0xB0;

    private readonly Func<int, byte> read;
    private readonly Action<byte> writeMode;
    private readonly Action wait;

    internal BoostController(Func<int, byte> read, Action<byte> writeMode, Action wait)
    {
        this.read = read;
        this.writeMode = writeMode;
        this.wait = wait;
    }

    internal static BoostCommand Parse(string[] args)
    {
        if (args.Length == 0)
            return BoostCommand.Toggle;
        if (args.Length != 1)
            return BoostCommand.Invalid;

        return args[0].ToLowerInvariant() switch
        {
            "toggle" or "--toggle" => BoostCommand.Toggle,
            "status" or "--status" => BoostCommand.Status,
            "on" or "--on" => BoostCommand.On,
            "off" or "--off" => BoostCommand.Off,
            "help" or "--help" or "-h" or "/?" => BoostCommand.Help,
            _ => BoostCommand.Invalid
        };
    }

    internal (byte Mode, bool Requested, bool Active) ReadStatus()
    {
        byte mode = read(ModeRegister);
        return (mode, (mode & BoostMask) != 0, (read(StatusRegister) & StatusMask) != 0);
    }

    internal bool? Execute(BoostCommand command)
    {
        if (command == BoostCommand.Status)
            return null;
        if (command != BoostCommand.Toggle && command != BoostCommand.On && command != BoostCommand.Off)
            throw new ArgumentException("Expected toggle, status, on or off.", nameof(command));

        var before = ReadStatus();
        bool enable = command == BoostCommand.On || (command == BoostCommand.Toggle && !before.Requested);
        if (!enable)
        {
            Disable();
            return false;
        }

        if (before.Requested)
        {
            Verify(expected: true, before.Mode);
            return true;
        }

        if (before.Active || (read(ProtectionRegister) & ProtectionMask) != 0)
            throw new InvalidOperationException("Cannot enable boost while EC state is transitioning or fan protection is active.");

        byte current = read(ModeRegister);
        if (current != before.Mode)
            throw new InvalidOperationException("EC mode changed before enabling. No write was sent.");

        try
        {
            writeMode((byte)(current | BoostMask));
            Verify(expected: true, current);
            return true;
        }
        catch (Exception enableError)
        {
            try
            {
                Disable();
            }
            catch (Exception cleanupError)
            {
                throw new AggregateException("Enable failed and boost off could not be verified.", enableError, cleanupError);
            }
            throw new InvalidOperationException("Enable failed. Boost off was verified.", enableError);
        }
    }

    private void Disable()
    {
        byte current = read(ModeRegister);
        if ((current & BoostMask) != 0)
            writeMode((byte)(current & ~BoostMask));
        Verify(expected: false, current);
    }

    private void Verify(bool expected, byte before)
    {
        for (int attempt = 0; attempt < 15; attempt++)
        {
            var current = ReadStatus();
            if ((current.Mode & ModeBits) != (before & ModeBits))
                throw new InvalidOperationException("EC profile bits changed during the operation.");

            if (current.Requested == expected && current.Active == expected)
                return;
            if (attempt < 14)
                wait();
        }
        throw new InvalidOperationException(expected ? "Boost on could not be verified." : "Boost off could not be verified.");
    }
}
