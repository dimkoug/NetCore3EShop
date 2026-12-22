using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace ShopProject.MVC.Controllers;

/// <summary>One-time messages shown by _AlertsPartial, which renders them as HTML.</summary>
internal static class AlertExtensions
{
    public static void Alert(this ITempDataDictionary tempData, string kind, string text) =>
        tempData.AlertHtml(kind, HtmlEncoder.Default.Encode(text));

    /// <param name="html">Must not contain anything a visitor typed.</param>
    public static void AlertHtml(this ITempDataDictionary tempData, string kind, string html)
    {
        tempData["Key"] = kind;
        tempData["Message"] = html;
    }
}
