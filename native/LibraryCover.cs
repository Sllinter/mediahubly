using Microsoft.Maui.Handlers;
#if WINDOWS
using NativeImage = Microsoft.UI.Xaml.Controls.Image;
using NativeBitmap = Microsoft.UI.Xaml.Media.Imaging.SoftwareBitmapSource;
using Windows.Graphics.Imaging;
#elif ANDROID
using NativeImage = Android.Widget.ImageView;
using NativeBitmap = Android.Graphics.Bitmap;
using BitmapFactory = Android.Graphics.BitmapFactory;
#endif

namespace MediaHubly;

// A decoded native image can be attached immediately, including when reversing scroll direction.
internal sealed class LibraryCover : View
{
    private static readonly CoverStore Store = new(
        Path.Combine(FileSystem.CacheDirectory, "library-covers"), new HttpClient());
    private static readonly SemaphoreSlim Decoders = new(2);
    private string key = "";
    private NativeBitmap? source;
    internal sealed record Ready(NativeBitmap Source);

    public void Bind(string url, CoverQueue<Ready> queue)
    {
        key = url;
        Set(queue.Get(url)?.Source);
    }

    public void Supply(string url, Ready cover)
    {
        if (key == url) Set(cover.Source);
    }

    public void Clear()
    {
        key = "";
        Set(null);
    }

    private void Set(NativeBitmap? bitmap)
    {
        if (ReferenceEquals(source, bitmap)) return;
        source = bitmap;
        if (Handler?.PlatformView is NativeImage native) Paint(native, bitmap);
    }

    private static void Paint(NativeImage native, NativeBitmap? bitmap)
    {
#if WINDOWS
        native.Source = bitmap;
#elif ANDROID
        native.SetImageBitmap(bitmap);
#endif
    }

    internal sealed class CoverHandler : ViewHandler<LibraryCover, NativeImage>
    {
        private static readonly PropertyMapper<LibraryCover, CoverHandler> CoverMapper = new(ViewMapper);
        public CoverHandler() : base(CoverMapper) { }
        protected override NativeImage CreatePlatformView()
        {
#if WINDOWS
            return new NativeImage { Stretch = Microsoft.UI.Xaml.Media.Stretch.UniformToFill };
#elif ANDROID
            var image = new NativeImage(Context);
            image.SetScaleType(NativeImage.ScaleType.CenterCrop);
            return image;
#endif
        }
        protected override void ConnectHandler(NativeImage platformView)
        {
            base.ConnectHandler(platformView);
            Paint(platformView, VirtualView.source);
        }
        protected override void DisconnectHandler(NativeImage platformView)
        {
            Paint(platformView, null);
            base.DisconnectHandler(platformView);
        }
    }

    public static async Task<(Ready Bitmap, long Bytes)> Prepare(string key, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        var bytes = await Store.ReadAsync(key, timeout.Token);
        await Decoders.WaitAsync(token);
        try
        {
#if WINDOWS
            using var stream = new MemoryStream(bytes, writable: false).AsRandomAccessStream();
            var decoder = await BitmapDecoder.CreateAsync(stream);
            token.ThrowIfCancellationRequested();
            double scale = Math.Min(1, 540d / Math.Max(decoder.PixelWidth, decoder.PixelHeight));
            var transform = new BitmapTransform
            {
                ScaledWidth = Math.Max(1u, (uint)(decoder.PixelWidth * scale)),
                ScaledHeight = Math.Max(1u, (uint)(decoder.PixelHeight * scale))
            };
            using var pixels = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied, transform, ExifOrientationMode.RespectExifOrientation,
                ColorManagementMode.DoNotColorManage);
            token.ThrowIfCancellationRequested();
            return await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                token.ThrowIfCancellationRequested();
                var bitmap = new NativeBitmap();
                await bitmap.SetBitmapAsync(pixels);
                return (new Ready(bitmap), (long)pixels.PixelWidth * pixels.PixelHeight * 4);
            });
#elif ANDROID
            using var options = new BitmapFactory.Options { InJustDecodeBounds = true };
            BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length, options);
            if (options.OutWidth <= 0 || options.OutHeight <= 0) throw new InvalidDataException("Capa inválida.");
            options.InJustDecodeBounds = false;
            int sample = 1;
            while (Math.Max(options.OutWidth, options.OutHeight) / sample > 800) sample *= 2;
            options.InSampleSize = sample;
            token.ThrowIfCancellationRequested();
            var bitmap = BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length, options)
                ?? throw new InvalidDataException("Capa inválida.");
            var largest = Math.Max(bitmap.Width, bitmap.Height);
            if (largest > 512)
            {
                var scaled = NativeBitmap.CreateScaledBitmap(bitmap, Math.Max(1, bitmap.Width * 512 / largest),
                    Math.Max(1, bitmap.Height * 512 / largest), true);
                if (!ReferenceEquals(scaled, bitmap)) bitmap.Dispose();
                bitmap = scaled;
            }
            return (new Ready(bitmap), (long)bitmap.AllocationByteCount);
#endif
        }
        finally { Decoders.Release(); }
    }
}
