
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Net;
using System.Globalization;

class Program
{
    class TextRun
    {
        public string Text = "";
        public string Font = "Helvetica";
        public float Size = 11;
        public bool Underline = false;
    }

    class TextLine
    {
        public List<TextRun> Runs = new List<TextRun>();
        public float Size = 11;
    }

    static List<TextLine> lines = new List<TextLine>();
    static TextLine currentLine = new TextLine();

    static string fontFamily = "Helvetica";
    static float defaultSize = 11;
    static float currentSize = 11;

    static bool bold = false;
    static bool italic = false;
    static bool underline = false;
    static bool preformatted = false;

    static int listLevel = 0;
    static bool orderedList = false;
    static int listNumber = 0;

    static float pageWidth = 595;
    static float pageHeight = 842;
    static float marginLeft = 50;
    static float marginRight = 50;
    static float marginTop = 50;
    static float marginBottom = 50;

    static float lineSpacing = 1.35f;

    static void Main(string[] args)
    {
        Console.BackgroundColor=ConsoleColor.White;
        Console.ForegroundColor=ConsoleColor.Black;

        Console.Clear();

        if (args.Length != 2)
        {
            Console.WriteLine("Usage:");
            Console.WriteLine("Html2Ps.exe input.html output.ps");
            return;
        }

        string inputFile = args[0];
        string outputFile = args[1];

        if (!File.Exists(inputFile))
        {
            Console.WriteLine("Error: Input file not found.");
            return;
        }

        try
        {
            string html = File.ReadAllText(inputFile, Encoding.UTF8);

            lines.Clear();
            currentLine = new TextLine();

            ConvertHtml(html);

            FlushLine();

            string postScript = GeneratePostScript();

            File.WriteAllText(
                outputFile,
                postScript,
                Encoding.ASCII
            );

            Console.WriteLine("Conversion completed.");
            Console.WriteLine("Input : " + inputFile);
            Console.WriteLine("Output: " + outputFile);
            Console.WriteLine("Lines : " + lines.Count);
        }
        catch (Exception ex)
        {
            Console.WriteLine("Error: " + ex.Message);
        }
    }

    static void ConvertHtml(string html)
    {
        html = Regex.Replace(
            html,
            @"<(script|style)\b[^>]*>.*?</\1\s*>",
            "",
            RegexOptions.IgnoreCase | RegexOptions.Singleline
        );

        html = Regex.Replace(
            html,
            @"<!--.*?-->",
            "",
            RegexOptions.Singleline
        );

        MatchCollection tokens = Regex.Matches(
            html,
            @"<[^>]+>|[^<]+",
            RegexOptions.Singleline
        );

        foreach (Match match in tokens)
        {
            string token = match.Value;

            if (token.StartsWith("<"))
            {
                ProcessTag(token);
            }
            else
            {
                ProcessText(token);
            }
        }

        FlushLine();
    }

    static void ProcessTag(string tag)
    {
        string nameMatch = Regex.Match(
            tag,
            @"^</?\s*([a-zA-Z0-9]+)"
        ).Groups[1].Value.ToLowerInvariant();

        if (nameMatch == "")
            return;

        bool closing = tag.StartsWith("</");

        if (closing)
        {
            switch (nameMatch)
            {
                case "b":
                case "strong":
                    bold = false;
                    break;

                case "i":
                case "em":
                    italic = false;
                    break;

                case "u":
                    underline = false;
                    break;

                case "pre":
                    preformatted = false;
                    break;

                case "h1":
                case "h2":
                case "h3":
                case "h4":
                case "h5":
                case "h6":
                case "p":
                case "div":
                case "section":
                case "article":
                case "blockquote":
                case "ul":
                case "ol":
                case "li":
                case "tr":
                case "table":
                case "header":
                case "footer":
                    NewParagraph();
                    break;

                case "td":
                case "th":
                    AddText("     ");
                    break;
            }

            return;
        }

        switch (nameMatch)
        {
            case "br":
                NewLine();
                break;

            case "hr":
                NewParagraph();
                AddText("----------------------------------------");
                NewParagraph();
                break;

            case "b":
            case "strong":
                bold = true;
                break;

            case "i":
            case "em":
                italic = true;
                break;

            case "u":
                underline = true;
                break;

            case "pre":
                NewParagraph();
                preformatted = true;
                currentSize = 9;
                break;

            case "h1":
                NewParagraph();
                currentSize = 24;
                bold = true;
                break;

            case "h2":
                NewParagraph();
                currentSize = 20;
                bold = true;
                break;

            case "h3":
                NewParagraph();
                currentSize = 16;
                bold = true;
                break;

            case "h4":
                NewParagraph();
                currentSize = 14;
                bold = true;
                break;

            case "h5":
            case "h6":
                NewParagraph();
                currentSize = 12;
                bold = true;
                break;

            case "p":
            case "div":
            case "section":
            case "article":
                NewParagraph();
                break;

            case "blockquote":
                NewParagraph();
                AddText("    ");
                italic = true;
                break;

            case "ul":
                NewParagraph();
                listLevel++;
                orderedList = false;
                listNumber = 0;
                break;

            case "ol":
                NewParagraph();
                listLevel++;
                orderedList = true;
                listNumber = 0;
                break;

            case "li":
                NewParagraph();

                string prefix = orderedList
                    ? (++listNumber).ToString() + ". "
                    : "- ";

                AddText(new string(' ', listLevel * 3) + prefix);
                break;

            case "table":
                NewParagraph();
                break;

            case "tr":
                NewParagraph();
                break;

            case "td":
            case "th":
                if (currentLine.Runs.Count > 0)
                    AddText(" | ");

                if (nameMatch == "th")
                    bold = true;
                break;
        }

        // Read basic inline font information.
        if (tag.IndexOf("style=", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            Match sizeMatch = Regex.Match(
                tag,
                @"font-size\s*:\s*(\d+)",
                RegexOptions.IgnoreCase
            );

            if (sizeMatch.Success)
            {
                float value;

                if (float.TryParse(
                    sizeMatch.Groups[1].Value,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out value))
                {
                    currentSize = Math.Max(6, Math.Min(36, value));
                }
            }

            if (Regex.IsMatch(tag, @"font-weight\s*:\s*(bold|[6-9]00)",
                RegexOptions.IgnoreCase))
                bold = true;

            if (Regex.IsMatch(tag, @"font-style\s*:\s*italic",
                RegexOptions.IgnoreCase))
                italic = true;

            if (Regex.IsMatch(tag, @"text-decoration\s*:\s*underline",
                RegexOptions.IgnoreCase))
                underline = true;
        }
    }

    static void ProcessText(string text)
    {
        text = WebUtility.HtmlDecode(text);

        if (!preformatted)
        {
            text = Regex.Replace(text, @"\s+", " ");
        }

        if (text.Length == 0)
            return;

        if (preformatted)
        {
            string[] parts = text.Replace("\r", "").Split('\n');

            for (int i = 0; i < parts.Length; i++)
            {
                AddText(parts[i]);

                if (i < parts.Length - 1)
                    NewLine();
            }
        }
        else
        {
            AddText(text);
        }
    }

    static string GetCurrentFont()
    {
        if (bold && italic)
            return fontFamily == "Times"
                ? "Times-BoldItalic"
                : "Helvetica-BoldOblique";

        if (bold)
            return fontFamily == "Times"
                ? "Times-Bold"
                : fontFamily + "-Bold";

        if (italic)
            return fontFamily == "Times"
                ? "Times-Italic"
                : fontFamily + "-Oblique";

        return fontFamily;
    }

    static void AddText(string text)
    {
        if (text == "")
            return;

        string[] words;

        if (preformatted)
            words = new string[] { text };
        else
            words = Regex.Split(text, @"(?<=\s)");

        foreach (string word in words)
        {
            if (word.Length == 0)
                continue;

            if (!preformatted && word.Contains("\n"))
            {
                string[] parts = word.Split('\n');

                for (int i = 0; i < parts.Length; i++)
                {
                    if (parts[i].Length > 0)
                        AddWord(parts[i]);

                    if (i < parts.Length - 1)
                        NewLine();
                }
            }
            else
            {
                AddWord(word);
            }
        }
    }

    static void AddWord(string word)
    {
        float availableWidth = pageWidth - marginLeft - marginRight;

        float currentWidth = GetLineWidth(currentLine);

        float wordWidth = word.Length * currentSize * 0.52f;

        if (!preformatted &&
            currentWidth + wordWidth > availableWidth &&
            currentLine.Runs.Count > 0)
        {
            NewLine();
        }

        TextRun run = new TextRun();

        run.Text = word;
        run.Font = GetCurrentFont();
        run.Size = currentSize;
        run.Underline = underline;

        currentLine.Runs.Add(run);
        currentLine.Size = Math.Max(currentLine.Size, currentSize);
    }

    static float GetLineWidth(TextLine line)
    {
        float width = 0;

        foreach (TextRun run in line.Runs)
        {
            width += run.Text.Length * run.Size * 0.52f;
        }

        return width;
    }

    static void NewLine()
    {
        FlushLine();
    }

    static void NewParagraph()
    {
        FlushLine();

        TextLine empty = new TextLine();
        empty.Size = currentSize;

        lines.Add(empty);
    }

    static void FlushLine()
    {
        if (currentLine.Runs.Count > 0)
        {
            lines.Add(currentLine);
            currentLine = new TextLine();
        }
    }

    static string GeneratePostScript()
    {
        StringBuilder ps = new StringBuilder();

        ps.AppendLine("%!PS-Adobe-3.0");
        ps.AppendLine("%%Creator: HTML2PS C# Converter");
        ps.AppendLine("%%Title: HTML to PostScript");
        ps.AppendLine("%%LanguageLevel: 2");
        ps.AppendLine("%%Pages: (atend)");
        ps.AppendLine("%%EndComments");

        ps.AppendLine("/Helvetica findfont 11 scalefont setfont");

        float y = pageHeight - marginTop;
        int page = 1;

        ps.AppendLine("%%Page: " + page + " " + page);

        foreach (TextLine line in lines)
        {
            float height = Math.Max(12, line.Size * lineSpacing);

            if (y - height < marginBottom)
            {
                ps.AppendLine("showpage");

                page++;
                y = pageHeight - marginTop;

                ps.AppendLine("%%Page: " + page + " " + page);
            }

            float x = marginLeft;

            foreach (TextRun run in line.Runs)
            {
                string safeText = EscapePostScript(run.Text);

                ps.AppendLine(
                    "/" + run.Font +
                    " findfont " +
                    run.Size.ToString(CultureInfo.InvariantCulture) +
                    " scalefont setfont"
                );

                ps.AppendLine(
                    x.ToString("0.00", CultureInfo.InvariantCulture) +
                    " " +
                    y.ToString("0.00", CultureInfo.InvariantCulture) +
                    " moveto"
                );

                ps.AppendLine("(" + safeText + ") show");

                float width = run.Text.Length * run.Size * 0.52f;

                if (run.Underline)
                {
                    float underlineY = y - 2;

                    ps.AppendLine(
                        "newpath " +
                        x.ToString("0.00", CultureInfo.InvariantCulture) +
                        " " +
                        underlineY.ToString("0.00", CultureInfo.InvariantCulture) +
                        " moveto " +
                        (x + width).ToString("0.00", CultureInfo.InvariantCulture) +
                        " " +
                        underlineY.ToString("0.00", CultureInfo.InvariantCulture) +
                        " lineto stroke"
                    );
                }

                x += width;
            }

            y -= height;
        }

        ps.AppendLine("showpage");
        ps.AppendLine("%%Trailer");
        ps.AppendLine("%%Pages: " + page);
        ps.AppendLine("%%EOF");

        return ps.ToString();
    }

    static string EscapePostScript(string text)
    {
        StringBuilder result = new StringBuilder();

        foreach (char c in text)
        {
            int value = c;

            if (c == '(' || c == ')' || c == '\\')
            {
                result.Append('\\');
                result.Append(c);
            }
            else if (value < 32 || value > 126)
            {
                // Use octal notation for non-ASCII characters.
                byte[] bytes = Encoding.GetEncoding(28591).GetBytes(
                    new char[] { c }
                );

                foreach (byte b in bytes)
                {
                    result.Append('\\');
                    result.Append(Convert.ToString(b, 8).PadLeft(3, '0'));
                }
            }
            else
            {
                result.Append(c);
            }
        }

        return result.ToString();
    }
}
