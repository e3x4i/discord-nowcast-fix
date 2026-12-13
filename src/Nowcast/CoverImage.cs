using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace Nowcast
{
	internal static class CoverImage
	{
		private const int MaxSide = 300;

		public static byte[] FromFile(string path)
		{
			using (FileStream fileStream = File.OpenRead(path))
			{
				byte[] array = new byte[6];
				fileStream.Read(array, 0, array.Length);
				if (GifImage.IsGif(array))
				{
					if (fileStream.Length > 2097152)
					{
						throw new InvalidDataException(Text.GifLimits);
					}
					fileStream.Position = 0L;
					byte[] array2 = new byte[(int)fileStream.Length];
					int i;
					int num;
					for (i = 0; i < array2.Length; i += num)
					{
						if ((num = fileStream.Read(array2, i, array2.Length - i)) <= 0)
						{
							break;
						}
					}
					if (i != array2.Length)
					{
						throw new InvalidDataException(Text.GifInvalid);
					}
					GifImage.Validate(array2);
					return array2;
				}
			}
			using (Bitmap bitmap = new Bitmap(path))
			{
				bool flag = !Image.IsAlphaPixelFormat(bitmap.PixelFormat);
				double num2 = Math.Min(1.0, 300.0 / (double)Math.Max(bitmap.Width, bitmap.Height));
				int width = Math.Max(1, (int)Math.Round((double)bitmap.Width * num2));
				int height = Math.Max(1, (int)Math.Round((double)bitmap.Height * num2));
				using (Bitmap bitmap2 = new Bitmap(width, height, flag ? PixelFormat.Format24bppRgb : PixelFormat.Format32bppArgb))
				{
					using (Graphics graphics = Graphics.FromImage(bitmap2))
					{
						graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
						graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
						graphics.DrawImage(bitmap, new Rectangle(0, 0, width, height));
					}
					return Encode(bitmap2, flag);
				}
			}
		}

		public static byte[] Prepare(byte[] image)
		{
			if (GifImage.IsGif(image))
			{
				GifImage.Validate(image);
				return image;
			}
			try
			{
				using (MemoryStream stream = new MemoryStream(image))
				{
					using (Bitmap bitmap = new Bitmap(stream))
					{
						bool isOpaque;
						Rectangle rectangle = ArtArea(bitmap, out isOpaque);
						bool num = rectangle.Width != bitmap.Width || rectangle.Height != bitmap.Height;
						double num2 = Math.Min(1.0, 300.0 / (double)Math.Max(rectangle.Width, rectangle.Height));
						if (!num && num2 >= 1.0)
						{
							return image;
						}
						int width = Math.Max(1, (int)Math.Round((double)rectangle.Width * num2));
						int height = Math.Max(1, (int)Math.Round((double)rectangle.Height * num2));
						using (Bitmap bitmap2 = new Bitmap(width, height, isOpaque ? PixelFormat.Format24bppRgb : PixelFormat.Format32bppArgb))
						{
							using (Graphics graphics = Graphics.FromImage(bitmap2))
							{
								using (ImageAttributes imageAttributes = new ImageAttributes())
								{
									graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
									graphics.SmoothingMode = SmoothingMode.HighQuality;
									graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
									if (isOpaque)
									{
										graphics.Clear(Color.Black);
									}
									imageAttributes.SetWrapMode(WrapMode.TileFlipXY);
									graphics.DrawImage(bitmap, new Rectangle(0, 0, width, height), rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height, GraphicsUnit.Pixel, imageAttributes);
								}
							}
							byte[] array = Encode(bitmap2, isOpaque);
							Log.Write("Cover prepared: " + bitmap.Width + "x" + bitmap.Height + ", " + image.Length / 1024 + " KB -> " + width + "x" + height + ", " + array.Length / 1024 + " KB");
							return array;
						}
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("Cover not prepared, sent as it is: " + ex.GetBaseException().Message);
				return image;
			}
		}

		private static Rectangle ArtArea(Bitmap source, out bool isOpaque)
		{
			int width = source.Width;
			int height = source.Height;
			Rectangle rectangle = new Rectangle(0, 0, width, height);
			isOpaque = true;
			if (!Image.IsAlphaPixelFormat(source.PixelFormat))
			{
				return rectangle;
			}
			isOpaque = false;
			if (width < 32 || height < 32)
			{
				return rectangle;
			}
			BitmapData bitmapData = source.LockBits(rectangle, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
			int stride;
			byte[] array;
			try
			{
				stride = bitmapData.Stride;
				if (stride < width * 4)
				{
					return rectangle;
				}
				array = new byte[stride * height];
				Marshal.Copy(bitmapData.Scan0, array, 0, array.Length);
			}
			finally
			{
				source.UnlockBits(bitmapData);
			}
			int[] array2 = new int[height];
			int[] array3 = new int[height];
			for (int i = 0; i < height; i++)
			{
				array2[i] = -1;
				array3[i] = -1;
				int num = i * stride;
				for (int j = 0; j < width; j++)
				{
					if (array[num + j * 4 + 3] > 32)
					{
						if (array2[i] < 0)
						{
							array2[i] = j;
						}
						array3[i] = j;
					}
				}
			}
			int num2 = -1;
			int num3 = -1;
			int num4 = 0;
			int num5 = -1;
			for (int k = 0; k <= height; k++)
			{
				int num6;
				if (k < height)
				{
					num6 = ((array2[k] >= 0) ? 1 : 0);
					if (num6 != 0 && num5 < 0)
					{
						num5 = k;
					}
				}
				else
				{
					num6 = 0;
				}
				if (num6 == 0 && num5 >= 0)
				{
					num4++;
					if (num2 < 0 || k - num5 > num3 - num2 + 1)
					{
						num2 = num5;
						num3 = k - 1;
					}
					num5 = -1;
				}
			}
			if (num4 >= 2)
			{
				int num7 = num3 - num2 + 1;
				if (num7 >= 32 && num7 >= height / 2)
				{
					int num8 = width;
					int num9 = 0;
					for (int l = num2; l <= num3; l++)
					{
						if (array2[l] >= 0 && array2[l] < num8)
						{
							num8 = array2[l];
						}
						if (array3[l] > num9)
						{
							num9 = array3[l];
						}
					}
					if (num9 - num8 + 1 >= 32)
					{
						rectangle = new Rectangle(num8, num2, num9 - num8 + 1, num7);
					}
				}
			}
			long num10 = 0L;
			for (int m = rectangle.Top; m < rectangle.Bottom; m++)
			{
				int num11 = m * stride;
				for (int n = rectangle.Left; n < rectangle.Right; n++)
				{
					if (array[num11 + n * 4 + 3] < 250)
					{
						num10++;
					}
				}
			}
			isOpaque = num10 * 200 <= (long)rectangle.Width * (long)rectangle.Height;
			return rectangle;
		}

		private static byte[] Encode(Bitmap picture, bool asJpeg)
		{
			using (MemoryStream memoryStream = new MemoryStream())
			{
				ImageCodecInfo imageCodecInfo = null;
				if (asJpeg)
				{
					ImageCodecInfo[] imageEncoders = ImageCodecInfo.GetImageEncoders();
					foreach (ImageCodecInfo imageCodecInfo2 in imageEncoders)
					{
						if (imageCodecInfo2.MimeType == "image/jpeg")
						{
							imageCodecInfo = imageCodecInfo2;
						}
					}
				}
				if (imageCodecInfo == null)
				{
					picture.Save(memoryStream, ImageFormat.Png);
					return memoryStream.ToArray();
				}
				using (EncoderParameters encoderParameters = new EncoderParameters(1))
				{
					encoderParameters.Param[0] = new EncoderParameter(Encoder.Quality, 88L);
					picture.Save(memoryStream, imageCodecInfo, encoderParameters);
					return memoryStream.ToArray();
				}
			}
		}

		public static string Fingerprint(byte[] image)
		{
			ulong num = 14695981039346656037uL;
			for (int i = 0; i < image.Length; i++)
			{
				num = (num ^ image[i]) * 1099511628211L;
			}
			return image.Length + ":" + num.ToString("x");
		}
	}
}
