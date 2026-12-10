using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace KolayExpert.Core
{
    /// <summary>
    /// Harici kütüphane gerektirmeyen basit .xlsx yazıcı.
    /// Tek sayfa, kalın başlık, kenarlıklar, sayı hücreleri, filtre, dondurulmuş başlık ve hücreye yerleşik resimler.
    /// </summary>
    public class XlsxWriter
    {
        private class Img { public int Row, Col; public byte[] Png; public int WidthPx, HeightPx; }

        private readonly List<string> _headers = new List<string>();
        private readonly List<object[]> _rows = new List<object[]>();
        private readonly List<string[]> _footer = new List<string[]>();
        private readonly List<Img> _images = new List<Img>();
        private readonly Dictionary<int, double> _colWidths = new Dictionary<int, double>();
        private double _imageRowHeightPt = 0;

        public string SheetName = "Liste";
        public string Title;

        public void SetHeaders(IEnumerable<string> headers) { _headers.Clear(); _headers.AddRange(headers); }

        /// <summary>Satır ekler. Değerler string veya double olabilir; sayıya benzeyen metinler sayı olarak yazılır.</summary>
        public int AddRow(object[] values) { _rows.Add(values); return _rows.Count - 1; }

        public void AddFooterLine(params string[] cells) { _footer.Add(cells); }

        public void SetColumnWidth(int col, double chars) { _colWidths[col] = chars; }

        /// <summary>Veri satırına (0 tabanlı) ve sütuna PNG resim yerleştirir.</summary>
        public void AddImage(int dataRow, int col, byte[] png, int widthPx, int heightPx)
        {
            _images.Add(new Img { Row = dataRow, Col = col, Png = png, WidthPx = widthPx, HeightPx = heightPx });
            _imageRowHeightPt = Math.Max(_imageRowHeightPt, heightPx * 0.75 + 6);
        }

        // ------------------------------------------------------------------
        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            if (File.Exists(path)) File.Delete(path);
            using (var fs = new FileStream(path, FileMode.CreateNew))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                bool hasImg = _images.Count > 0;
                Put(zip, "[Content_Types].xml", ContentTypes(hasImg));
                Put(zip, "_rels/.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                    "</Relationships>");
                Put(zip, "xl/workbook.xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
                    "<sheets><sheet name=\"" + X(SafeSheetName(SheetName)) + "\" sheetId=\"1\" r:id=\"rId1\"/></sheets>" +
                    (_headers.Count > 0 ? "<definedNames><definedName name=\"_xlnm._FilterDatabase\" localSheetId=\"0\" hidden=\"1\">" +
                        X("'" + SafeSheetName(SheetName) + "'!$A$" + HeaderRow + ":$" + ColName(_headers.Count - 1) + "$" + (HeaderRow + _rows.Count)) +
                        "</definedName></definedNames>" : "") +
                    "</workbook>");
                Put(zip, "xl/_rels/workbook.xml.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
                    "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
                    "</Relationships>");
                Put(zip, "xl/styles.xml", Styles());
                Put(zip, "xl/worksheets/sheet1.xml", Sheet(hasImg));

                if (hasImg)
                {
                    Put(zip, "xl/worksheets/_rels/sheet1.xml.rels",
                        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                        "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                        "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing\" Target=\"../drawings/drawing1.xml\"/>" +
                        "</Relationships>");
                    Put(zip, "xl/drawings/drawing1.xml", Drawing());
                    var rels = new StringBuilder();
                    rels.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
                    rels.Append("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
                    for (int i = 0; i < _images.Count; i++)
                    {
                        rels.Append("<Relationship Id=\"rId" + (i + 1) + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"../media/image" + (i + 1) + ".png\"/>");
                        ZipArchiveEntry e = zip.CreateEntry("xl/media/image" + (i + 1) + ".png", CompressionLevel.NoCompression);
                        using (Stream s = e.Open()) s.Write(_images[i].Png, 0, _images[i].Png.Length);
                    }
                    rels.Append("</Relationships>");
                    Put(zip, "xl/drawings/_rels/drawing1.xml.rels", rels.ToString());
                }
            }
        }

        private int HeaderRow { get { return string.IsNullOrEmpty(Title) ? 1 : 3; } }

        private static void Put(ZipArchive zip, string name, string content)
        {
            ZipArchiveEntry e = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(content);
        }

        private static string ContentTypes(bool img)
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                   "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                   "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                   "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                   (img ? "<Default Extension=\"png\" ContentType=\"image/png\"/>" : "") +
                   "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                   "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
                   "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
                   (img ? "<Override PartName=\"/xl/drawings/drawing1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.drawing+xml\"/>" : "") +
                   "</Types>";
        }

        // Stil indeksleri: 0 varsayılan, 1 başlık, 2 metin hücresi, 3 sayı hücresi, 4 başlık satırı (title), 5 alt bilgi kalın
        private static string Styles()
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                   "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
                                      "<fonts count=\"4\">" +
                   "<font><sz val=\"10\"/><name val=\"Calibri\"/></font>" +
                   "<font><b/><sz val=\"10\"/><color rgb=\"FFFFFFFF\"/><name val=\"Calibri\"/></font>" +
                   "<font><b/><sz val=\"14\"/><name val=\"Calibri\"/></font>" +
                   "<font><b/><sz val=\"10\"/><name val=\"Calibri\"/></font>" +
                   "</fonts>" +
                   "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
                   "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF2F5597\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>" +
                   "<borders count=\"2\"><border><left/><right/><top/><bottom/><diagonal/></border>" +
                   "<border><left style=\"thin\"><color rgb=\"FFB0B0B0\"/></left><right style=\"thin\"><color rgb=\"FFB0B0B0\"/></right>" +
                   "<top style=\"thin\"><color rgb=\"FFB0B0B0\"/></top><bottom style=\"thin\"><color rgb=\"FFB0B0B0\"/></bottom><diagonal/></border></borders>" +
                   "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
                   "<cellXfs count=\"6\">" +
                   "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
                   "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\" wrapText=\"1\"/></xf>" +
                   "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyBorder=\"1\" applyAlignment=\"1\"><alignment vertical=\"center\" wrapText=\"1\"/></xf>" +
                   "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf>" +
                   "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
                   "<xf numFmtId=\"0\" fontId=\"3\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
                   "</cellXfs>" +
                   "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>" +
                   "</styleSheet>";
        }

        private string Sheet(bool hasImg)
        {
            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">");
            int hr = HeaderRow;
            sb.Append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"" + hr + "\" topLeftCell=\"A" + (hr + 1) +
                      "\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
            sb.Append("<sheetFormatPr defaultRowHeight=\"15\"/>");

            int ncol = Math.Max(_headers.Count, 1);
            sb.Append("<cols>");
            for (int c = 0; c < ncol; c++)
            {
                double w;
                if (!_colWidths.TryGetValue(c, out w)) w = AutoWidth(c);
                sb.Append("<col min=\"" + (c + 1) + "\" max=\"" + (c + 1) + "\" width=\"" + w.ToString(CultureInfo.InvariantCulture) + "\" customWidth=\"1\"/>");
            }
            sb.Append("</cols><sheetData>");

            if (!string.IsNullOrEmpty(Title))
                sb.Append("<row r=\"1\" ht=\"22\" customHeight=\"1\">" + StrCell(0, 1, Title, 4) + "</row>");

            sb.Append("<row r=\"" + hr + "\" ht=\"30\" customHeight=\"1\">");
            for (int c = 0; c < _headers.Count; c++) sb.Append(StrCell(c, hr, _headers[c], 1));
            sb.Append("</row>");

            var imgRows = new HashSet<int>();
            foreach (Img im in _images) imgRows.Add(im.Row);

            for (int r = 0; r < _rows.Count; r++)
            {
                int rr = hr + 1 + r;
                sb.Append("<row r=\"" + rr + "\"" + (imgRows.Contains(r) || (hasImg && _imageRowHeightPt > 0)
                    ? " ht=\"" + _imageRowHeightPt.ToString("0.#", CultureInfo.InvariantCulture) + "\" customHeight=\"1\"" : "") + ">");
                object[] row = _rows[r];
                for (int c = 0; c < row.Length; c++) sb.Append(Cell(c, rr, row[c]));
                sb.Append("</row>");
            }

            int fr = hr + _rows.Count + 2;
            foreach (string[] f in _footer)
            {
                sb.Append("<row r=\"" + fr + "\">");
                for (int c = 0; c < f.Length; c++)
                {
                    double d;
                    if (c > 0 && TryNumber(f[c], out d)) sb.Append(NumCell(c, fr, d, 5));
                    else sb.Append(StrCell(c, fr, f[c], 5));
                }
                sb.Append("</row>");
                fr++;
            }
            sb.Append("</sheetData>");
            if (_headers.Count > 0)
                sb.Append("<autoFilter ref=\"A" + hr + ":" + ColName(_headers.Count - 1) + (hr + _rows.Count) + "\"/>");
            sb.Append("<pageMargins left=\"0.4\" right=\"0.4\" top=\"0.5\" bottom=\"0.5\" header=\"0.3\" footer=\"0.3\"/>");
            sb.Append("<pageSetup orientation=\"landscape\" paperSize=\"9\" fitToWidth=\"1\" fitToHeight=\"0\"/>");
            if (hasImg) sb.Append("<drawing r:id=\"rId1\"/>");
            sb.Append("</worksheet>");
            return sb.ToString();
        }

        private double AutoWidth(int c)
        {
            int max = c < _headers.Count ? Math.Min(_headers[c].Length, 18) : 8;
            foreach (object[] r in _rows)
                if (c < r.Length && r[c] != null) max = Math.Max(max, Convert.ToString(r[c], CultureInfo.CurrentCulture).Length);
            return Math.Min(60, Math.Max(6, max * 1.1 + 2));
        }

        private string Cell(int c, int r, object v)
        {
            if (v == null) return "<c r=\"" + ColName(c) + r + "\" s=\"2\"/>";
            if (v is double || v is int || v is float || v is decimal)
            {
                double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                if (double.IsNaN(d) || double.IsInfinity(d)) return "<c r=\"" + ColName(c) + r + "\" s=\"2\"/>";
                return NumCell(c, r, d, 3);
            }
            string s = Convert.ToString(v, CultureInfo.CurrentCulture);
            double num;
            if (TryNumber(s, out num)) return NumCell(c, r, num, 3);
            return StrCell(c, r, s, 2);
        }

        private static bool TryNumber(string s, out double d)
        {
            d = 0;
            if (string.IsNullOrWhiteSpace(s) || s.Length > 15) return false;
            if (s.StartsWith("0") && s.Length > 1 && char.IsDigit(s[1])) return false; // 0012 gibi kodlar metin kalsın
            return double.TryParse(s, NumberStyles.Float, CultureInfo.CurrentCulture, out d);
        }

        private static string NumCell(int c, int r, double d, int style)
        {
            return "<c r=\"" + ColName(c) + r + "\" s=\"" + style + "\"><v>" + d.ToString("R", CultureInfo.InvariantCulture) + "</v></c>";
        }

        private static string StrCell(int c, int r, string s, int style)
        {
            return "<c r=\"" + ColName(c) + r + "\" s=\"" + style + "\" t=\"inlineStr\"><is><t xml:space=\"preserve\">" + X(s) + "</t></is></c>";
        }

        private string Drawing()
        {
            const long emuPerPx = 9525;
            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sb.Append("<xdr:wsDr xmlns:xdr=\"http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">");
            for (int i = 0; i < _images.Count; i++)
            {
                Img im = _images[i];
                int row0 = HeaderRow + im.Row; // 0 tabanlı satır indeksi (başlık satırının hemen altı)
                sb.Append("<xdr:oneCellAnchor>");
                sb.Append("<xdr:from><xdr:col>" + im.Col + "</xdr:col><xdr:colOff>" + (3 * emuPerPx) + "</xdr:colOff><xdr:row>" + row0 +
                          "</xdr:row><xdr:rowOff>" + (3 * emuPerPx) + "</xdr:rowOff></xdr:from>");
                sb.Append("<xdr:ext cx=\"" + (im.WidthPx * emuPerPx) + "\" cy=\"" + (im.HeightPx * emuPerPx) + "\"/>");
                sb.Append("<xdr:pic><xdr:nvPicPr><xdr:cNvPr id=\"" + (i + 2) + "\" name=\"Resim " + (i + 1) + "\"/><xdr:cNvPicPr><a:picLocks noChangeAspect=\"1\"/></xdr:cNvPicPr></xdr:nvPicPr>");
                sb.Append("<xdr:blipFill><a:blip r:embed=\"rId" + (i + 1) + "\"/><a:stretch><a:fillRect/></a:stretch></xdr:blipFill>");
                sb.Append("<xdr:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"" + (im.WidthPx * emuPerPx) + "\" cy=\"" + (im.HeightPx * emuPerPx) +
                          "\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></xdr:spPr></xdr:pic>");
                sb.Append("<xdr:clientData/></xdr:oneCellAnchor>");
            }
            sb.Append("</xdr:wsDr>");
            return sb.ToString();
        }

        public static string ColName(int c)
        {
            string s = "";
            c++;
            while (c > 0) { int m = (c - 1) % 26; s = (char)('A' + m) + s; c = (c - 1) / 26; }
            return s;
        }

        private static string SafeSheetName(string n)
        {
            if (string.IsNullOrWhiteSpace(n)) n = "Liste";
            foreach (char ch in new[] { '\\', '/', '?', '*', '[', ']', ':' }) n = n.Replace(ch, '-');
            return n.Length > 31 ? n.Substring(0, 31) : n;
        }

        private static string X(string s)
        {
            if (s == null) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s)
            {
                // XML'de geçersiz kontrol karakterlerini at
                if (ch < 0x20 && ch != '\t' && ch != '\n' && ch != '\r') continue;
                sb.Append(ch);
            }
            return SecurityElement.Escape(sb.ToString());
        }
    }
}
