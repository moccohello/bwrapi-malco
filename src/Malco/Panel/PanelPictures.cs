using System.IO;

namespace Malco.Panel
{
    internal static class PanelPictures
    {
        private const string Prefix = "Malco.Panel.pictures.";

        public static bool Has(string feature) =>
            typeof(PanelPictures).Assembly.GetManifestResourceInfo(Prefix + feature) != null;

        public static byte[] Load(string feature)
        {
            using var stream = typeof(PanelPictures).Assembly.GetManifestResourceStream(Prefix + feature);
            if (stream == null) return null;
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            return copy.ToArray();
        }
    }
}
