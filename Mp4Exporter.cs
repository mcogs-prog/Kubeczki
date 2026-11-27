using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;

namespace Kubeczki
{
    public static class Mp4Exporter
    {
        public static async Task SaveMp4Async(List<byte[]> bgraFrames, int width, int height, string outputPath, uint fps = 30)
        {
            if (bgraFrames.Count == 0) return;

            var videoProps = VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8, (uint)width, (uint)height);
            videoProps.FrameRate.Numerator = fps;
            videoProps.FrameRate.Denominator = 1;

            var descriptor = new VideoStreamDescriptor(videoProps);
            var mss = new MediaStreamSource(descriptor)
            {
                CanSeek = false,
                BufferTime = TimeSpan.Zero,
                Duration = TimeSpan.FromSeconds((double)bgraFrames.Count / fps)
            };

            int frameIdx = 0;
            long frameDurationTicks = TimeSpan.TicksPerSecond / fps;

            mss.SampleRequested += (_, args) =>
            {
                if (frameIdx >= bgraFrames.Count) { args.Request.Sample = null; return; }
                var bytes = bgraFrames[frameIdx];
                var sample = MediaStreamSample.CreateFromBuffer(bytes.AsBuffer(), TimeSpan.FromTicks(frameIdx * frameDurationTicks));
                sample.Duration = TimeSpan.FromTicks(frameDurationTicks);
                sample.KeyFrame = (frameIdx % fps == 0);
                args.Request.Sample = sample;
                frameIdx++;
            };

            var profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);
            profile.Video.Width = (uint)width;
            profile.Video.Height = (uint)height;
            profile.Video.FrameRate.Numerator = fps;
            profile.Video.FrameRate.Denominator = 1;
            profile.Video.Bitrate = 12_000_000;
            profile.Audio = null;

            using var fs = File.Open(outputPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
            using var ras = fs.AsRandomAccessStream();

            var transcoder = new MediaTranscoder { HardwareAccelerationEnabled = true };
            var prep = await transcoder.PrepareMediaStreamSourceTranscodeAsync(mss, ras, profile);
            if (!prep.CanTranscode)
                throw new InvalidOperationException($"Nie można zakodować MP4: {prep.FailureReason}");

            await prep.TranscodeAsync();
        }

        public static byte[] BitmapToBottomUpBgra(BitmapSource src, int targetW, int targetH)
        {
            BitmapSource working = src;
            if (src.PixelWidth != targetW || src.PixelHeight != targetH)
                working = new TransformedBitmap(src, new ScaleTransform((double)targetW / src.PixelWidth, (double)targetH / src.PixelHeight));

            var conv = new FormatConvertedBitmap(working, PixelFormats.Bgra32, null, 0);
            int stride = targetW * 4;
            byte[] topDown = new byte[targetH * stride];
            conv.CopyPixels(topDown, stride, 0);

            byte[] bottomUp = new byte[targetH * stride];
            for (int y = 0; y < targetH; y++)
                Buffer.BlockCopy(topDown, y * stride, bottomUp, (targetH - 1 - y) * stride, stride);
            return bottomUp;
        }
    }
}
