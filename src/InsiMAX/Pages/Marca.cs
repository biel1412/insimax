using Microsoft.AspNetCore.Html;

namespace InsiMAX.Pages;

/// <summary>Identidade visual InsiMAX: símbolo "iM" (i + M ascendente) e logotipo.</summary>
public static class Marca
{
    public const string Laranja = "#F2542D";
    public const string Grafite = "#15120F";
    public const string Papel = "#F6F2EC";

    /// <summary>Desenho do símbolo em viewBox 0 0 48 48.</summary>
    public static string Simbolo(string corHaste) =>
        $"<rect x='2' y='19' width='9' height='27' rx='2' fill='{corHaste}'/>" +
        $"<circle cx='6.5' cy='8.5' r='5.2' fill='{Laranja}'/>" +
        $"<polyline points='20,46 20,23 28.5,32 41.5,12 41.5,46' fill='none' stroke='{Laranja}' stroke-width='9' stroke-linejoin='round'/>";

    /// <summary>Símbolo para fundo escuro (escuro=true) ou claro.</summary>
    public static IHtmlContent Icone(int tam = 30, bool escuro = true) =>
        new HtmlString($"<svg class='brand-sym' width='{tam}' height='{tam}' viewBox='0 0 48 48' aria-hidden='true'>{Simbolo(escuro ? Papel : Grafite)}</svg>");
}
