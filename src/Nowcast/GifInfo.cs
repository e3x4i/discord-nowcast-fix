using System.IO;

namespace Nowcast
{
	internal static class GifInfo
	{
		internal static string Describe(string path)
		{
			FileInfo fileInfo = new FileInfo(path);
			if (fileInfo.Length > 67108864)
			{
				throw new InvalidDataException("Выбери GIF до 64 МиБ.");
			}
			using (FileStream input = File.OpenRead(path))
			{
				using (BinaryReader binaryReader = new BinaryReader(input))
				{
					if (!GifImage.IsGif(binaryReader.ReadBytes(6)))
					{
						throw new InvalidDataException("Это не GIF.");
					}
					int num = binaryReader.ReadUInt16();
					int num2 = binaryReader.ReadUInt16();
					int num3 = binaryReader.ReadByte();
					int num4 = 0;
					Skip(binaryReader, 2);
					if ((num3 & 0x80) != 0)
					{
						Skip(binaryReader, 3 * (1 << (num3 & 7) + 1));
					}
					while (true)
					{
						switch ((int)binaryReader.ReadByte())
						{
						case 33:
							binaryReader.ReadByte();
							Blocks(binaryReader);
							break;
						default:
							throw new InvalidDataException("Повреждён контейнер GIF.");
						case 44:
							Skip(binaryReader, 8);
							num3 = binaryReader.ReadByte();
							if ((num3 & 0x80) != 0)
							{
								Skip(binaryReader, 3 * (1 << (num3 & 7) + 1));
							}
							binaryReader.ReadByte();
							Blocks(binaryReader);
							num4++;
							if (num4 > 10000)
							{
								throw new InvalidDataException("Слишком много кадров для подготовки.");
							}
							break;
						case 59:
							if (num4 == 0 || num == 0 || num2 == 0)
							{
								throw new InvalidDataException("Пустой GIF.");
							}
							return num + " × " + num2 + " · " + num4 + " кадров · " + ((double)fileInfo.Length / 1024.0).ToString("F1") + " КиБ";
						}
					}
				}
			}
		}

		private static void Skip(BinaryReader r, int count)
		{
			if (r.BaseStream.Length - r.BaseStream.Position < count)
			{
				throw new InvalidDataException("Обрезанный GIF.");
			}
			r.BaseStream.Position += count;
		}

		private static void Blocks(BinaryReader r)
		{
			int count;
			while ((count = r.ReadByte()) != 0)
			{
				Skip(r, count);
			}
		}
	}
}
