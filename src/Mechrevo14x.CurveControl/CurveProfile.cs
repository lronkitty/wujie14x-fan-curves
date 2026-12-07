namespace Mechrevo14x.CurveControl;

internal sealed record CurvePoint(int? Up, int? Down, int Duty);

internal sealed record CurveProfile(CurvePoint[] Main, CurvePoint[] Second)
{
    internal const int Count = 16;
    internal const int TableSize = 96;

    internal byte[] Encode(byte[] original)
    {
        var bytes = (byte[])original.Clone();
        WriteCurve(Main, bytes.AsSpan(0, 48));
        WriteCurve(Second, bytes.AsSpan(48, 48));
        return bytes;
    }

    internal void Validate()
    {
        ValidateCurve(Main, "主风扇");
        ValidateCurve(Second, "第二风扇");
    }

    private static void ValidateCurve(CurvePoint[] points, string label)
    {
        if (points is null || points.Length != Count || points.Any(p => p is null))
            throw new InvalidOperationException($"{label}需要 16 个有效点。");

        for (int i = 0; i < points.Length; i++)
        {
            CurvePoint point = points[i];
            bool invalidUp = i == 0 ? point.Up.HasValue : point.Up is null or < 0 or > 254;
            bool invalidDown = i == Count - 1 ? point.Down.HasValue : point.Down is null or < 0 or > 254;
            if (invalidUp || invalidDown || point.Duty is < 0 or > 100)
                throw new InvalidOperationException($"{label}第 {i + 1} 点的字段或边界无效。");
            if (i == 0) continue;
            CurvePoint previous = points[i - 1];
            if (point.Up <= previous.Up || point.Down <= previous.Down || point.Duty < previous.Duty || previous.Down >= point.Up)
                throw new InvalidOperationException($"{label}第 {i + 1} 点未保持升降温顺序、回滞或占空比顺序。");
        }
    }

    private static void WriteCurve(CurvePoint[] points, Span<byte> bytes)
    {
        for (int i = 0; i < Count; i++)
        {
            bytes[i] = i < Count - 1 ? (byte)points[i + 1].Up!.Value : byte.MaxValue;
            if (i > 0) bytes[16 + i] = (byte)points[i - 1].Down!.Value;
            bytes[32 + i] = (byte)(points[i].Duty * 2);
        }
    }
}
