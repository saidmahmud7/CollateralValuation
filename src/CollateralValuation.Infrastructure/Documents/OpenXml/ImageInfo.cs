namespace CollateralValuation.Infrastructure.Documents.OpenXml;

/// <summary>Размер изображения в пикселях по заголовку PNG / JPEG / GIF / BMP (без внешних библиотек).</summary>
public static class ImageInfo
{
    public static (int Width, int Height, string Extension) Read(byte[] data, string contentType)
    {
        if (data.Length > 24 && data[0] == 0x89 && data[1] == 'P' && data[2] == 'N' && data[3] == 'G')
            return (BigEndian(data, 16), BigEndian(data, 20), "png");

        if (data.Length > 4 && data[0] == 0xFF && data[1] == 0xD8)
        {
            var i = 2;
            while (i + 9 < data.Length)
            {
                if (data[i] != 0xFF) { i++; continue; }
                var marker = data[i + 1];
                var len = (data[i + 2] << 8) | data[i + 3];
                if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
                    return ((data[i + 7] << 8) | data[i + 8], (data[i + 5] << 8) | data[i + 6], "jpeg");
                i += 2 + len;
            }
            return (800, 600, "jpeg");
        }

        if (data.Length > 10 && data[0] == 'G' && data[1] == 'I' && data[2] == 'F')
            return (data[6] | (data[7] << 8), data[8] | (data[9] << 8), "gif");

        if (data.Length > 26 && data[0] == 'B' && data[1] == 'M')
            return (BitConverter.ToInt32(data, 18), Math.Abs(BitConverter.ToInt32(data, 22)), "bmp");

        var ext = contentType.Contains("png") ? "png" : contentType.Contains("gif") ? "gif" : "jpeg";
        return (800, 600, ext);
    }

    public static string ContentTypeFor(string ext) => ext switch
    {
        "png" => "image/png",
        "gif" => "image/gif",
        "bmp" => "image/bmp",
        _ => "image/jpeg"
    };

    /// <summary>Вписывает изображение в рамку, сохраняя пропорции. Возвращает размер в EMU.</summary>
    public static (long Cx, long Cy) FitEmu(int widthPx, int heightPx, double maxWidthCm, double maxHeightCm)
    {
        const double emuPerCm = 360000;
        if (widthPx <= 0 || heightPx <= 0) { widthPx = 4; heightPx = 3; }
        var scale = Math.Min(maxWidthCm / widthPx, maxHeightCm / heightPx);
        return ((long)(widthPx * scale * emuPerCm), (long)(heightPx * scale * emuPerCm));
    }

    private static int BigEndian(byte[] d, int o) => (d[o] << 24) | (d[o + 1] << 16) | (d[o + 2] << 8) | d[o + 3];
}
