namespace Malco.Data
{
    internal static class WorkerOrderSemantics
    {
        public static bool IsIdle(int orderId) => orderId is 1 or 2 or 3 or 23 or 117;
        public static bool IsGas(int orderId) => orderId is 81 or 82 or 83 or 84;
        public static bool IsMineral(int orderId) => orderId is 79 or 80 or 85 or 86 or 87 or 88 or 89 or 90;
        public static bool IsGenericHarvest(int orderId) => orderId == 79 || orderId == 80;
        public static bool IsResourceTransition(int orderId) => orderId == 91 || orderId == 151;
    }
}
