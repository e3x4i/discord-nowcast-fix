using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace Nowcast
{
	internal static class GifImage
	{
		public const int MaxBytes = 2097152;

		public const int MaxSide = 512;

		public const int MaxFrames = 200;

		public const long MaxPixels = 40000000L;

		public static bool IsGif(byte[] data)
		{
			if (data != null && data.Length >= 6 && data[0] == 71 && data[1] == 73 && data[2] == 70 && data[3] == 56 && (data[4] == 55 || data[4] == 57))
			{
				return data[5] == 97;
			}
			return false;
		}

		private static int Word(BinaryReader reader)
		{
			return reader.ReadUInt16();
		}

		private static void Skip(BinaryReader reader, int count)
		{
			if (count > reader.BaseStream.Length - reader.BaseStream.Position)
			{
				throw new EndOfStreamException();
			}
			reader.BaseStream.Position += count;
		}

		private static void Blocks(BinaryReader reader)
		{
			int count;
			while ((count = reader.ReadByte()) != 0)
			{
				Skip(reader, count);
			}
		}

		private static void Limit(bool exceeded)
		{
			if (exceeded)
			{
				throw new InvalidDataException(Text.GifLimits);
			}
		}

		public static void Validate(byte[] data)
		{
			Limit(data.Length > 2097152);
			try
			{
				if (!IsGif(data))
				{
					throw new InvalidDataException(Text.GifInvalid);
				}
				using (MemoryStream memoryStream = new MemoryStream(data))
				{
					using (BinaryReader binaryReader = new BinaryReader(memoryStream))
					{
						Skip(binaryReader, 6);
						int num = Word(binaryReader);
						int num2 = Word(binaryReader);
						Limit(num > 512 || num2 > 512);
						if (num == 0 || num2 == 0)
						{
							throw new InvalidDataException(Text.GifInvalid);
						}
						int num3 = binaryReader.ReadByte();
						Skip(binaryReader, 2);
						if ((num3 & 0x80) != 0)
						{
							Skip(binaryReader, 3 * (1 << (num3 & 7) + 1));
						}
						int num4 = 0;
						while (true)
						{
							switch ((int)binaryReader.ReadByte())
							{
							case 59:
								if (num4 == 0 || memoryStream.Position != memoryStream.Length)
								{
									throw new InvalidDataException(Text.GifInvalid);
								}
								goto end_IL_009d;
							case 33:
								binaryReader.ReadByte();
								Blocks(binaryReader);
								break;
							default:
								throw new InvalidDataException(Text.GifInvalid);
							case 44:
							{
								int num5 = Word(binaryReader);
								int num6 = Word(binaryReader);
								int num7 = Word(binaryReader);
								int num8 = Word(binaryReader);
								if (num7 == 0 || num8 == 0 || num5 + num7 > num || num6 + num8 > num2)
								{
									throw new InvalidDataException(Text.GifInvalid);
								}
								num4++;
								Limit(num4 > 200 || (long)num * (long)num2 * num4 > 40000000);
								num3 = binaryReader.ReadByte();
								if ((num3 & 0x80) != 0)
								{
									Skip(binaryReader, 3 * (1 << (num3 & 7) + 1));
								}
								binaryReader.ReadByte();
								Blocks(binaryReader);
								break;
							}
							}
							continue;
							end_IL_009d:
							break;
						}
					}
				}
				using (MemoryStream stream = new MemoryStream(data))
				{
					using (Image image = Image.FromStream(stream, true, true))
					{
						using (Bitmap image2 = new Bitmap(image.Width, image.Height))
						{
							using (Graphics graphics = Graphics.FromImage(image2))
							{
								int frameCount = image.GetFrameCount(FrameDimension.Time);
								Limit(frameCount > 200 || (long)image.Width * (long)image.Height * frameCount > 40000000);
								for (int i = 0; i < frameCount; i++)
								{
									image.SelectActiveFrame(FrameDimension.Time, i);
									graphics.DrawImageUnscaled(image, 0, 0);
								}
							}
						}
					}
				}
			}
			catch (InvalidDataException)
			{
				throw;
			}
			catch (Exception innerException)
			{
				throw new InvalidDataException(Text.GifInvalid, innerException);
			}
		}
	}
}
