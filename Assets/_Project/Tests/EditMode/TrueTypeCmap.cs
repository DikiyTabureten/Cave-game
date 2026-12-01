using System;
using System.Collections.Generic;
using System.IO;

namespace CaveGame.Tests
{
    /// <summary>
    /// Символы, у которых в TTF/OTF есть глиф: читает таблицу cmap (подтаблица формата 4, Unicode BMP).
    /// Нужна тестам: у динамического <see cref="UnityEngine.Font"/> HasCharacter отвечает «да» на любой символ.
    /// </summary>
    public sealed class TrueTypeCmap
    {
        private readonly HashSet<int> _codes = new HashSet<int>();

        public static TrueTypeCmap Load(string path) => new TrueTypeCmap(File.ReadAllBytes(path));

        public TrueTypeCmap(byte[] data)
        {
            int numTables = U16(data, 4);
            int cmap = -1;
            for (int i = 0; i < numTables; i++)
            {
                int record = 12 + i * 16;
                if (data[record] == 'c' && data[record + 1] == 'm' && data[record + 2] == 'a' && data[record + 3] == 'p')
                {
                    cmap = (int)U32(data, record + 8);
                    break;
                }
            }
            if (cmap < 0) throw new InvalidDataException("В шрифте нет таблицы cmap");

            int subtables = U16(data, cmap + 2);
            for (int i = 0; i < subtables; i++)
            {
                int platform = U16(data, cmap + 4 + i * 8);
                int encoding = U16(data, cmap + 4 + i * 8 + 2);
                int offset = cmap + (int)U32(data, cmap + 4 + i * 8 + 4);
                bool unicode = platform == 0 || (platform == 3 && encoding == 1);
                if (unicode && U16(data, offset) == 4)
                {
                    ReadFormat4(data, offset);
                    return;
                }
            }
            throw new InvalidDataException("В cmap нет подтаблицы Unicode формата 4");
        }

        public bool Has(char c) => _codes.Contains(c);

        private void ReadFormat4(byte[] data, int table)
        {
            int segCount = U16(data, table + 6) / 2;
            int endCodes = table + 14;
            int startCodes = endCodes + segCount * 2 + 2;
            int idDeltas = startCodes + segCount * 2;
            int idRangeOffsets = idDeltas + segCount * 2;

            for (int s = 0; s < segCount; s++)
            {
                int end = U16(data, endCodes + s * 2);
                int start = U16(data, startCodes + s * 2);
                int delta = U16(data, idDeltas + s * 2);
                int rangeOffsetPos = idRangeOffsets + s * 2;
                int rangeOffset = U16(data, rangeOffsetPos);

                for (int code = start; code <= end && code != 0xFFFF; code++)
                {
                    int glyph;
                    if (rangeOffset == 0)
                    {
                        glyph = (code + delta) & 0xFFFF;
                    }
                    else
                    {
                        int pos = rangeOffsetPos + rangeOffset + (code - start) * 2;
                        glyph = U16(data, pos);
                        if (glyph != 0) glyph = (glyph + delta) & 0xFFFF;
                    }
                    if (glyph != 0) _codes.Add(code);
                }
            }
        }

        private static int U16(byte[] d, int i) => (d[i] << 8) | d[i + 1];
        private static uint U32(byte[] d, int i) => (uint)((d[i] << 24) | (d[i + 1] << 16) | (d[i + 2] << 8) | d[i + 3]);
    }
}
