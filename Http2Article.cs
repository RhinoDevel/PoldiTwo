
//    P.O.L.D.I. 2 - Private Offline Local Digital Intelligence Two
//    Copyright (C) 2026  Marcel Timm, RhinoDevel
//
//    This program is free software: you can redistribute it and/or modify
//    it under the terms of the GNU General Public License as published by
//    the Free Software Foundation, either version 3 of the License, or
//    (at your option) any later version.
//
//    This program is distributed in the hope that it will be useful,
//    but WITHOUT ANY WARRANTY; without even the implied warranty of
//    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
//    GNU General Public License for more details.
//
//    You should have received a copy of the GNU General Public License
//    along with this program.  If not, see <https://www.gnu.org/licenses/>.

// Marcel Timm, RhinoDevel, 2026sep29

using AngleSharp;
using AngleSharp.Js;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

// Tested:
// - https://github.com/RhinoDevel/cbmtapepi
// - https://www.tagesschau.de/wirtschaft/technologie/space-x-raketenstart-100.html
// - https://www.bbc.com/travel/article/20260924-the-1000-year-old-story-behind-bluetooth
// - https://www.zenrows.com/blog/anglesharp
// - https://www.nachdenkseiten.de/?p=156731
// - https://www.einhell-service.com/de_DE/3413246-ge-cm-36-43-li-m-solo.html
// - https://jorenar.com/c-esoterica
// - https://www.espruino.com/ReferenceBANGLEJS2
// - https://forum.classic-computing.de/forum/index.php?thread/35710-pet-9-video-theorie-und-reparatur/&postID=634038#post634038
// - https://tamiyabase.com/forum/33-vintage-tamiya-original-build-or-restoration/19081-lunchbox-rear-axle-springs-are-they-right
// - https://www.dwd.de/DE/leistungen/klimadatendeutschland/mittelwerte/sonne_8110_fest_html.html?view=nasPublication
// - http://www.mainbyte.com/ts1000/
// - https://pi-hole.net/

namespace PoldiTwo;

internal static class Http2Article
{
    /// <remarks>
    /// Original source:
    /// 
    /// https://github.com/mozilla/readability/blob/d7949dc47dd9ed9ee1d3b34ffdcf3bce28cde435/Readability.js
    /// 
    /// Note: The original source was patched, search for "RhinoDevel" in the
    ///       JavaScript file.
    /// </remarks>
    private static readonly string _pathReadabilityJs = Path.Combine(
        AppContext.BaseDirectory, "Readability.js");

    private static readonly string _readabilityJs = File.ReadAllText(
        _pathReadabilityJs);

    private static async Task<string> GetWithoutScripts(string url, string html)
    {
        using var ctx = BrowsingContext.New(); // Default context configuration.
        using var doc = await ctx.OpenAsync(
            r => r.Content(html).Address(url));

        foreach (var script in doc.QuerySelectorAll("script").ToList())
        {
            script.Remove(); // In-place
        }
        return "<!DOCTYPE html>" + doc.DocumentElement.OuterHtml;
    }

    /// <summary>
    /// Try to get the "main article" (HTML) via Readability.js
    /// </summary>
    private static async Task<string?> GetMainArticle(string url, string html)
    {
        var extractJs = @"
(function() // IIFE
{
let o = { text: null };

try
{
    const res = new Readability(document, { serializer: el => el }).parse();

    // Replace links with Markdown equivalents to keep them.
    res.content.querySelectorAll('a').forEach(
        link =>
        {
            const text = link.textContent.trim();

            // Using absolute, not relative links.
            const href = link.href/*link.getAttribute('href')*/;

            if (0 < text.length && 0 < href.length)
            {
                link.replaceWith(`[${text}](${href})`);
            }
        });

    o.text = res.content.innerText; // Throws an exception on error.
}
catch
{
    // Nothing to do.
}
return JSON.stringify(o);
})();";
        using var ctx = BrowsingContext.New(
            Configuration.Default.WithCss().WithJs());
        using var doc = await ctx.OpenAsync(r => r.Content(html).Address(url));
        var json = doc.ExecuteScript(_readabilityJs + "\n;\n" + extractJs)
                ?.ToString();
        using var result = JsonDocument.Parse(json!);
        var retVal = result.RootElement.GetProperty("text").GetString();

        if (retVal is null)
        {
            Log.Line("Error: Failed to extract article!");
        }
        return retVal;
    }

    private static async Task<string?> GetPreparedHtml(
        string url, string html, bool mainArticleRequested)
    {
        var withoutScripts = await GetWithoutScripts(url, html);
        string? mainArticle;

        if(withoutScripts is null)
        {
            return null; // (called method logged on error)
        }

        if(!mainArticleRequested)
        {
            return withoutScripts;
        }

        mainArticle = await GetMainArticle(url, withoutScripts);
        if(mainArticle is null)
        {
            Log.Line($"Returning full/original HTML without scripts, because \"main article\" extraction failed..");
            return withoutScripts;
        }
        return mainArticle;
    }

    /// <summary>
    /// Return text content from given <paramref name="url"/>, if it is either
    /// detected as text or HTML. Return null, if neither text, nor HTML. If it
    /// is detected as HTML, scripts will always be removed before returning the
    /// HTML to the caller. If <paramref name="mainArticleIfHtml"/> is
    /// set/enabled, this method attempts to return the "main article" from the
    /// HTML, only (while returning links in Markdown format).
    /// </summary>
    internal static async Task<string?> Get(
        string url, bool mainArticleIfHtml, CancellationToken ct)
    {
        (string Content, string? ContentType)? resp;

        // Throws an exception, if user canceled.
        resp = await Http.GetContentAsync(url, ct);
        if(resp is null)
        {
            return null; // (called method logged on error)
        }

        // See:
        // https://developer.mozilla.org/en-US/docs/Web/HTTP/Guides/MIME_types

        // Always trusting an explicit file ending, here.
        if(url.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
            || url.EndsWith(".htm", StringComparison.OrdinalIgnoreCase)
            || resp.Value.ContentType == "text/html")
        {
            Log.Line("Detected HTML via file ending or content type.");
            return await GetPreparedHtml( // (method logs on error)
                url, resp.Value.Content, mainArticleIfHtml);
        }

        if(resp.Value.ContentType == "application/json"
            || resp.Value.ContentType == "application/xml"
            || resp.Value.ContentType == "application/toml"
            || resp.Value.ContentType == "application/yaml"
            || resp.Value.ContentType == "application/javascript"
            || (resp.Value.ContentType is not null
                && (resp.Value.ContentType.StartsWith("text/")
                    || resp.Value.ContentType.EndsWith("+json")
                    || resp.Value.ContentType.EndsWith("+xml"))))
        {
            Log.Line("Detected (non-HTML) text via content type.");
            return resp.Value.Content;
        }

        Log.Line($"Warning: Neither HTML, nor text content received from \"{url}\", returning null..");
        return null;      
    }
}
