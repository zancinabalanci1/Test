using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace Test.Services
{
    public enum SlogCelice
    {
        Besedilo,
        Glava,
        Datum,
        Ura,
        Znesek,
        DatumInUra,
        Stevilo
    }

    public record CelicaXlsx(object? Vrednost, SlogCelice Slog = SlogCelice.Besedilo);

    // Minimalen zapis datoteke .xlsx (Office Open XML) z enim listom, brez zunanjih knjižnic (US-27).
    public static class XlsxZapis
    {
        private static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

        public const string TipVsebine = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        public static byte[] Ustvari(string imeLista, IReadOnlyList<string> glava, IReadOnlyList<IReadOnlyList<CelicaXlsx>> vrstice, IReadOnlyList<double> sirine)
        {
            using var tok = new MemoryStream();
            using (var zip = new ZipArchive(tok, ZipArchiveMode.Create, leaveOpen: true))
            {
                Dodaj(zip, "[Content_Types].xml", """
                    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                    <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                    <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                    <Default Extension="xml" ContentType="application/xml"/>
                    <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
                    <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                    <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
                    </Types>
                    """);
                Dodaj(zip, "_rels/.rels", """
                    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                    <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                    <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
                    </Relationships>
                    """);
                Dodaj(zip, "xl/_rels/workbook.xml.rels", """
                    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                    <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                    <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
                    <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
                    </Relationships>
                    """);
                Dodaj(zip, "xl/workbook.xml", new XDocument(
                    new XElement(S + "workbook", new XAttribute(XNamespace.Xmlns + "r", R),
                        new XElement(S + "sheets",
                            new XElement(S + "sheet", new XAttribute("name", imeLista), new XAttribute("sheetId", 1), new XAttribute(R + "id", "rId1"))))).ToString());
                Dodaj(zip, "xl/styles.xml", Slogi);
                Dodaj(zip, "xl/worksheets/sheet1.xml", List(glava, vrstice, sirine).ToString(SaveOptions.DisableFormatting));
            }

            return tok.ToArray();
        }

        private static XDocument List(IReadOnlyList<string> glava, IReadOnlyList<IReadOnlyList<CelicaXlsx>> vrstice, IReadOnlyList<double> sirine)
        {
            var podatki = new XElement(S + "sheetData", Vrstica(1, glava.Select(g => new CelicaXlsx(g, SlogCelice.Glava)).ToList()));
            for (var i = 0; i < vrstice.Count; i++)
            {
                podatki.Add(Vrstica(i + 2, vrstice[i]));
            }

            var zadnja = $"{Stolpec(glava.Count - 1)}{vrstice.Count + 1}";
            return new XDocument(new XElement(S + "worksheet",
                // Glava ostane vidna ob pomikanju.
                new XElement(S + "sheetViews", new XElement(S + "sheetView", new XAttribute("workbookViewId", 0),
                    new XElement(S + "pane", new XAttribute("ySplit", 1), new XAttribute("topLeftCell", "A2"), new XAttribute("activePane", "bottomLeft"), new XAttribute("state", "frozen")))),
                new XElement(S + "cols", sirine.Select((s, i) => new XElement(S + "col",
                    new XAttribute("min", i + 1), new XAttribute("max", i + 1), new XAttribute("width", s.ToString(CultureInfo.InvariantCulture)), new XAttribute("customWidth", 1)))),
                podatki,
                new XElement(S + "autoFilter", new XAttribute("ref", $"A1:{zadnja}"))));
        }

        private static XElement Vrstica(int stevilka, IReadOnlyList<CelicaXlsx> celice) =>
            new(S + "row", new XAttribute("r", stevilka), celice.Select((c, i) => Celica($"{Stolpec(i)}{stevilka}", c)));

        private static XElement Celica(string naslov, CelicaXlsx celica)
        {
            var element = new XElement(S + "c", new XAttribute("r", naslov), new XAttribute("s", (int)celica.Slog));
            switch (celica.Vrednost)
            {
                case null:
                    break;
                case DateTime cas when celica.Slog == SlogCelice.Ura:
                    element.Add(new XElement(S + "v", Stevilo(cas.TimeOfDay.TotalDays)));
                    break;
                case DateTime cas:
                    element.Add(new XElement(S + "v", Stevilo(cas.ToOADate())));
                    break;
                case decimal znesek:
                    element.Add(new XElement(S + "v", znesek.ToString(CultureInfo.InvariantCulture)));
                    break;
                case int celo:
                    element.Add(new XElement(S + "v", celo.ToString(CultureInfo.InvariantCulture)));
                    break;
                default:
                    element.Add(new XAttribute("t", "inlineStr"), new XElement(S + "is", new XElement(S + "t", celica.Vrednost.ToString())));
                    break;
            }

            return element;
        }

        // 0 → A, 25 → Z, 26 → AA
        public static string Stolpec(int indeks)
        {
            var ime = string.Empty;
            for (var i = indeks + 1; i > 0; i = (i - 1) / 26)
            {
                ime = (char)('A' + (i - 1) % 26) + ime;
            }

            return ime;
        }

        private static string Stevilo(double vrednost) => vrednost.ToString("R", CultureInfo.InvariantCulture);

        private static void Dodaj(ZipArchive zip, string pot, string vsebina)
        {
            using var pisalec = new StreamWriter(zip.CreateEntry(pot, CompressionLevel.Fastest).Open(), new UTF8Encoding(false));
            pisalec.Write(vsebina);
        }

        // Indeksi slogov se ujemajo z vrednostmi SlogCelice.
        private const string Slogi = """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
            <numFmts count="4">
            <numFmt numFmtId="164" formatCode="d. m. yyyy"/>
            <numFmt numFmtId="165" formatCode="hh:mm"/>
            <numFmt numFmtId="166" formatCode="#,##0.00 &quot;€&quot;"/>
            <numFmt numFmtId="167" formatCode="d. m. yyyy hh:mm"/>
            </numFmts>
            <fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><color rgb="FFFFFFFF"/><name val="Calibri"/></font></fonts>
            <fills count="3"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill><fill><patternFill patternType="solid"><fgColor rgb="FF0D6EFD"/><bgColor indexed="64"/></patternFill></fill></fills>
            <borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders>
            <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
            <cellXfs count="7">
            <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>
            <xf numFmtId="0" fontId="1" fillId="2" borderId="0" xfId="0" applyFont="1" applyFill="1"/>
            <xf numFmtId="164" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
            <xf numFmtId="165" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
            <xf numFmtId="166" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
            <xf numFmtId="167" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
            <xf numFmtId="1" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
            </cellXfs>
            <cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>
            </styleSheet>
            """;
    }
}
