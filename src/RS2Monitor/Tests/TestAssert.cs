namespace RS2Monitor;

internal static class TestAssert
{
    public static void Check(bool condition) { if (!condition) throw new Exception("Assertion failed"); }
}
