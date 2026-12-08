using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>Which product field the search text should be matched against.</summary>
    internal enum ProductSearchField
    {
        AllFields,
        Name,
        Category,
        Unit
    }

    /// <summary>Stock buckets used by the product filter bar.</summary>
    internal enum ProductStockFilter
    {
        AllStock,
        InStock,
        LowStock,
        OutOfStock
    }

    /// <summary>Ordering options shown on the Products page and POS grid.</summary>
    internal enum ProductSortOrder
    {
        NameAscending,
        PriceLowToHigh,
        PriceHighToLow,
        StockLowToHigh,
        RecentlyAdded
    }

    /// <summary>One contiguous run of text, marked when it matched the search.</summary>
    internal sealed class TextSegment
    {
        public int Start { get; set; }
        public int Length { get; set; }
        public bool IsMatch { get; set; }
    }

    /// <summary>
    /// Shared matching, filtering and highlighting for the Products page and the
    /// POS grid. Matching ignores case, extra spaces and matches anywhere in the
    /// text. Every word in the search must appear in the selected field(s).
    /// </summary>
    internal static class ProductSearch
    {
        public static string[] Tokens(string term)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return new string[0];
            }

            string[] parts = term.Split(
                new char[] { ' ', '\t', '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries);

            List<string> tokens = new List<string>();

            for (int i = 0; i < parts.Length; i++)
            {
                string token = parts[i].Trim();

                if (token.Length > 0)
                {
                    tokens.Add(token);
                }
            }

            return tokens.ToArray();
        }

        public static string Normalize(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            StringBuilder builder = new StringBuilder(value.Length);
            bool inSpace = false;

            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];

                if (char.IsWhiteSpace(c))
                {
                    if (builder.Length > 0 && !inSpace)
                    {
                        builder.Append(' ');
                        inSpace = true;
                    }
                }
                else
                {
                    builder.Append(c);
                    inSpace = false;
                }
            }

            return builder.ToString().Trim();
        }

        public static bool Matches(Product product, string term, ProductSearchField field)
        {
            if (product == null)
            {
                return false;
            }

            string[] tokens = Tokens(term);

            if (tokens.Length == 0)
            {
                return true;
            }

            string haystack;

            switch (field)
            {
                case ProductSearchField.Name:
                    haystack = product.ProductName;
                    break;

                case ProductSearchField.Category:
                    haystack = product.Category;
                    break;

                case ProductSearchField.Unit:
                    haystack = product.Unit;
                    break;

                default:
                    haystack =
                        (product.ProductName ?? string.Empty) + " " +
                        (product.Category ?? string.Empty) + " " +
                        (product.Unit ?? string.Empty);
                    break;
            }

            haystack = Normalize(haystack);

            for (int i = 0; i < tokens.Length; i++)
            {
                if (haystack.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return false;
                }
            }

            return true;
        }

        public static bool NameMatches(Product product, string term)
        {
            return Matches(product, term, ProductSearchField.Name);
        }

        public static bool MatchesCategory(Product product, string category)
        {
            if (product == null)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(category) ||
                string.Equals(category, "All", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return string.Equals(
                Normalize(product.Category),
                Normalize(category),
                StringComparison.OrdinalIgnoreCase);
        }

        public static bool MatchesStock(Product product, ProductStockFilter filter)
        {
            if (product == null)
            {
                return false;
            }

            switch (filter)
            {
                case ProductStockFilter.InStock:
                    return product.CurrentStock > 0;

                case ProductStockFilter.LowStock:
                    return product.CurrentStock > 0 &&
                           product.CurrentStock <= product.ReorderLevel;

                case ProductStockFilter.OutOfStock:
                    return product.CurrentStock <= 0;

                default:
                    return true;
            }
        }

        public static List<Product> Filter(
            IEnumerable<Product> source,
            string term,
            ProductSearchField field,
            ProductStockFilter stock,
            string category)
        {
            List<Product> results = new List<Product>();

            if (source == null)
            {
                return results;
            }

            foreach (Product product in source)
            {
                if (product == null)
                {
                    continue;
                }

                if (!MatchesCategory(product, category))
                {
                    continue;
                }

                if (!MatchesStock(product, stock))
                {
                    continue;
                }

                if (!Matches(product, term, field))
                {
                    continue;
                }

                results.Add(product);
            }

            return results;
        }

        public static void Sort(List<Product> products, ProductSortOrder order)
        {
            if (products == null || products.Count < 2)
            {
                return;
            }

            products.Sort(delegate (Product a, Product b)
            {
                int result;

                switch (order)
                {
                    case ProductSortOrder.PriceLowToHigh:
                        result = a.SellingPrice.CompareTo(b.SellingPrice);
                        break;

                    case ProductSortOrder.PriceHighToLow:
                        result = b.SellingPrice.CompareTo(a.SellingPrice);
                        break;

                    case ProductSortOrder.StockLowToHigh:
                        result = a.CurrentStock.CompareTo(b.CurrentStock);
                        break;

                    case ProductSortOrder.RecentlyAdded:
                        return b.ProductID.CompareTo(a.ProductID);

                    default:
                        result = string.Compare(
                            a.ProductName,
                            b.ProductName,
                            StringComparison.CurrentCultureIgnoreCase);
                        break;
                }

                if (result == 0)
                {
                    result = string.Compare(
                        a.ProductName,
                        b.ProductName,
                        StringComparison.CurrentCultureIgnoreCase);
                }

                if (result == 0)
                {
                    result = a.ProductID.CompareTo(b.ProductID);
                }

                return result;
            });
        }

        public static string EmptyMessage(string term)
        {
            string quoted = string.IsNullOrWhiteSpace(term)
                ? "these filters"
                : "'" + term.Trim() + "'";

            return "No products match " + quoted +
                   ". Try another word or clear the filters.";
        }

        /// <summary>
        /// Draws wrapped text inside a card, painting matching runs with the same
        /// tint used by the Products grid. Words are laid out one line at a time
        /// so the highlight never splits across a line break.
        /// </summary>
        public static void DrawHighlightedWrappedText(
            Graphics g,
            string text,
            Font font,
            Rectangle bounds,
            Color ink,
            Color highlightInk,
            Color highlightBack,
            string term)
        {
            if (g == null || font == null || string.IsNullOrEmpty(text) ||
                bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            string normalized = Normalize(text);

            if (normalized.Length == 0)
            {
                return;
            }

            const TextFormatFlags flags =
                TextFormatFlags.NoPadding |
                TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix;

            string[] words = normalized.Split(' ');
            int lineHeight = TextRenderer.MeasureText("Ag", font, Size.Empty, flags).Height;
            int spaceWidth = TextRenderer.MeasureText(" ", font, Size.Empty, flags).Width;

            if (lineHeight <= 0)
            {
                return;
            }

            int x = bounds.X;
            int y = bounds.Y;

            GraphicsState state = g.Save();
            g.SetClip(bounds);

            for (int i = 0; i < words.Length; i++)
            {
                string word = words[i];

                if (word.Length == 0)
                {
                    continue;
                }

                Size size = TextRenderer.MeasureText(word, font, Size.Empty, flags);

                if (x > bounds.X && x + size.Width > bounds.Right)
                {
                    x = bounds.X;
                    y += lineHeight;
                }

                if (y + lineHeight > bounds.Bottom)
                {
                    break;
                }

                DrawHighlightedText(
                    g,
                    word,
                    font,
                    new Rectangle(x, y, size.Width + 2, lineHeight),
                    ink,
                    highlightInk,
                    highlightBack,
                    term,
                    ContentAlignment.MiddleLeft);

                x += size.Width + spaceWidth;
            }

            g.Restore(state);
        }

        /// <summary>
        /// Splits text into normal and matching runs. Each search word is marked
        /// wherever it appears, which also copes with extra spaces in the query.
        /// </summary>
        public static List<TextSegment> Segments(string text, string term)
        {
            List<TextSegment> segments = new List<TextSegment>();

            if (string.IsNullOrEmpty(text))
            {
                return segments;
            }

            bool[] matched = new bool[text.Length];
            string[] tokens = Tokens(term);

            for (int t = 0; t < tokens.Length; t++)
            {
                string token = tokens[t];
                int from = 0;

                while (from < text.Length)
                {
                    int index = text.IndexOf(
                        token,
                        from,
                        StringComparison.OrdinalIgnoreCase);

                    if (index < 0)
                    {
                        break;
                    }

                    for (int i = index; i < index + token.Length; i++)
                    {
                        matched[i] = true;
                    }

                    from = index + Math.Max(1, token.Length);
                }
            }

            int runStart = 0;
            bool runMatch = matched[0];

            for (int i = 1; i <= text.Length; i++)
            {
                bool next = i < text.Length ? matched[i] : !runMatch;

                if (i == text.Length || next != runMatch)
                {
                    segments.Add(new TextSegment
                    {
                        Start = runStart,
                        Length = i - runStart,
                        IsMatch = runMatch
                    });

                    runStart = i;
                    runMatch = next;
                }
            }

            return segments;
        }

        /// <summary>
        /// Draws a single line of text, painting matching runs with a tint and
        /// the accent ink. Used by the Products grid so matches are easy to spot.
        /// </summary>
        public static void DrawHighlightedText(
            Graphics g,
            string text,
            Font font,
            Rectangle bounds,
            Color ink,
            Color highlightInk,
            Color highlightBack,
            string term,
            ContentAlignment alignment)
        {
            if (g == null || font == null || string.IsNullOrEmpty(text) ||
                bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            const TextFormatFlags flags =
                TextFormatFlags.NoPadding |
                TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix;

            Size full = TextRenderer.MeasureText(text, font, Size.Empty, flags);

            if (full.Width <= 0)
            {
                return;
            }

            int x = bounds.X;

            if (alignment == ContentAlignment.MiddleRight ||
                alignment == ContentAlignment.TopRight ||
                alignment == ContentAlignment.BottomRight)
            {
                x = bounds.Right - full.Width;
            }
            else if (alignment == ContentAlignment.MiddleCenter ||
                     alignment == ContentAlignment.TopCenter ||
                     alignment == ContentAlignment.BottomCenter)
            {
                x = bounds.X + ((bounds.Width - full.Width) / 2);
            }

            int textHeight = full.Height;
            int y = bounds.Y + ((bounds.Height - textHeight) / 2);

            List<TextSegment> segments = Segments(text, term);

            GraphicsState state = g.Save();
            g.SetClip(bounds);

            for (int i = 0; i < segments.Count; i++)
            {
                TextSegment segment = segments[i];
                string part = text.Substring(segment.Start, segment.Length);

                if (part.Length == 0)
                {
                    continue;
                }

                Size size = TextRenderer.MeasureText(part, font, Size.Empty, flags);

                if (segment.IsMatch)
                {
                    using (SolidBrush brush = new SolidBrush(highlightBack))
                    {
                        g.FillRectangle(
                            brush,
                            new Rectangle(x, y, size.Width, textHeight));
                    }
                }

                TextRenderer.DrawText(
                    g,
                    part,
                    font,
                    new Point(x, y),
                    segment.IsMatch ? highlightInk : ink,
                    flags);

                x += size.Width;
            }

            g.Restore(state);
        }
    }
}
