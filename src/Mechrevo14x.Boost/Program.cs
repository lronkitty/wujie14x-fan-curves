using System;

namespace FanControl.Mechrevo14x;

internal static class Program
{
    private const string Usage = "Usage: Mechrevo14x.Boost.exe [toggle|status|on|off|--help]";

    private static int Main(string[] args)
    {
        BoostCommand command = BoostController.Parse(args);
        if (command == BoostCommand.Help || command == BoostCommand.Invalid)
        {
            Console.WriteLine(Usage);
            return command == BoostCommand.Help ? 0 : 2;
        }

        try
        {
            if (SupportedHardware.CreateRpmSource(Console.Error.WriteLine) == null)
                throw new InvalidOperationException("Expected WUJIE14XA and the reviewed OEM driver.");

            if (command != BoostCommand.Status && !OemBoostTransport.SupportsWrites())
                throw new InvalidOperationException("Boost writes are validated only for BIOS N.1.13MRO14 and EC 1.32.");

            return new OemBoostTransport().Use((controller, handle) =>
            {
                bool? expected = controller.Execute(command);
                var state = controller.ReadStatus();
                var rpm = RpmReader.Read(address => OemAcpiRpmSource.ReadByte(handle, address));
                string boost = state.Requested == state.Active ? (state.Active ? "ON" : "OFF") : "TRANSITION";
                Console.WriteLine($"Boost: {boost} (control: {(state.Requested ? "on" : "off")}, EC status: {(state.Active ? "on" : "off")})");
                Console.WriteLine($"Main: {rpm.Main?.ToString() ?? "unavailable"} RPM");
                Console.WriteLine($"Second: {rpm.Second?.ToString() ?? "unavailable"} RPM");
                if (expected.HasValue && (state.Requested != expected.Value || state.Active != expected.Value))
                    throw new InvalidOperationException("EC boost state changed after command verification.");
                return state.Requested == state.Active ? 0 : 1;
            });
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Mechrevo14x.Boost: {ex.Message}");
            return 1;
        }
    }
}
