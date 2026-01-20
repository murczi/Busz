#nullable enable
using Enums;

namespace Structs
{
    public static class SessionType
    {
        public static ConnectionMode StartMode { get; set; } = ConnectionMode.None;
        public static string PlayerName { get; set; } = "Player";
        public static string HostIp { get; set; } = "127.0.0.1";
        public static ushort Port { get; set; } = 7778;
    }
}