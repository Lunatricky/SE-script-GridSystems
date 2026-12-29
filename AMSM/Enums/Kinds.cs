namespace IngameScript
{
    partial class Program
    {
        enum MotherAlert
        {
            None = 0,
            NoCamera = 1,
            NoController = 2,
            NoConnector = 3
        }

        static class MotherLabels
        {
            public static string AlertLabel(MotherAlert a)
            {
                switch (a)
                {
                    case MotherAlert.NoCamera: return "NO CAMERA";
                    case MotherAlert.NoController: return "NO CONTROLLER";
                    case MotherAlert.NoConnector: return "NO CONNECTOR";
                    default: return "OK";
                }
            }
        }
    }
}
