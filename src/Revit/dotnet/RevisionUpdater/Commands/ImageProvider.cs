using System.Windows.Media;

namespace RevisionUpdater.Commands;

internal class ImageProvider
{
    internal static bool DarkMode { get; set; }

    internal static ImageSource GetImageFromPngStream(string pngName)
    {
        if (DarkMode)
            pngName += "_dark";

        // Retrieve the PNG as an object
        var resourceObject = Resources.ResourceManager.GetObject(pngName);

        if (resourceObject is byte[] pngBytes)
        {
            using (var stream = new System.IO.MemoryStream(pngBytes))
            {
                // Create a BitmapImage from the memory stream
                var bitmapImage = new System.Windows.Media.Imaging.BitmapImage();
                bitmapImage.BeginInit();
                bitmapImage.StreamSource = stream;
                bitmapImage.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; // Ensure the stream can be closed
                bitmapImage.EndInit();
                bitmapImage.Freeze(); // Make it thread-safe and immutable
                return bitmapImage;
            }
        }

        throw new ArgumentException($"Resource '{pngName}' is not a valid PNG or cannot be found.");
    }
}