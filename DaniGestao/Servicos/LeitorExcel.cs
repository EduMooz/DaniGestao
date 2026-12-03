using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace DaniGestao.Servicos;

/// <summary>
/// Lê planilhas do Excel (.xlsx) sem instalar nenhum pacote.
/// Um .xlsx é um arquivo .zip com vários XML dentro:
///   xl/workbook.xml          → nomes das abas
///   xl/_rels/workbook.xml.rels → em qual arquivo está cada aba
///   xl/sharedStrings.xml     → os textos (as células guardam só o número do texto)
///   xl/worksheets/sheetN.xml → as células de cada aba
/// Células com fórmula já trazem o último resultado calculado pelo Excel, e é esse valor que lemos.
/// </summary>
public static class LeitorExcel
{
    private static readonly XNamespace Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace NsRel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace NsPacote = "http://schemas.openxmlformats.org/package/2006/relationships";

    /// <summary>Abre o arquivo e devolve todas as abas com suas células.</summary>
    public static List<AbaExcel> Ler(Stream arquivo)
    {
        ZipArchive zip;
        try
        {
            zip = new ZipArchive(arquivo, ZipArchiveMode.Read);
        }
        catch (InvalidDataException)
        {
            // Não é um .zip: é outro tipo de arquivo, um .xls antigo renomeado ou uma planilha protegida por senha
            throw new InvalidDataException("Não consegui abrir o arquivo: ele não é uma planilha .xlsx (ou está protegido por senha).");
        }
        using var _ = zip;

        var textos = LerTextos(zip);
        var workbook = LerXml(zip, "xl/workbook.xml") ?? throw new InvalidDataException("O arquivo não é uma planilha do Excel (.xlsx).");
        var rels = LerXml(zip, "xl/_rels/workbook.xml.rels");

        var abas = new List<AbaExcel>();
        foreach (var sheet in workbook.Descendants(Ns + "sheet"))
        {
            var nome = (string?)sheet.Attribute("name") ?? "";
            var relId = (string?)sheet.Attribute(NsRel + "id");
            var alvo = rels?.Elements(NsPacote + "Relationship").FirstOrDefault(r => (string?)r.Attribute("Id") == relId)?.Attribute("Target")?.Value;
            if (alvo is null) continue;

            // O caminho pode vir como "worksheets/sheet1.xml" ou "/xl/worksheets/sheet1.xml"
            var caminho = alvo.StartsWith('/') ? alvo.TrimStart('/') : "xl/" + alvo;
            var xml = LerXml(zip, caminho);
            if (xml is null) continue;

            abas.Add(new AbaExcel(nome, LerCelulas(xml, textos)));
        }
        return abas;
    }

    private static XElement? LerXml(ZipArchive zip, string caminho)
    {
        var entrada = zip.GetEntry(caminho);
        if (entrada is null) return null;
        using var s = entrada.Open();
        return XDocument.Load(s).Root;
    }

    /// <summary>Lista de textos compartilhados (cada &lt;si&gt; é um texto; pode ter partes com formatação diferente).</summary>
    private static List<string> LerTextos(ZipArchive zip)
    {
        var xml = LerXml(zip, "xl/sharedStrings.xml");
        if (xml is null) return [];
        return xml.Elements(Ns + "si").Select(TextoDoElemento).ToList();
    }

    /// <summary>Junta os pedaços &lt;t&gt; de um texto, ignorando a "leitura fonética" (&lt;rPh&gt;) do Excel japonês.</summary>
    private static string TextoDoElemento(XElement el) =>
        string.Concat(el.Descendants(Ns + "t").Where(t => t.Parent?.Name != Ns + "rPh").Select(t => t.Value));

    private static Dictionary<(int Linha, int Coluna), string> LerCelulas(XElement planilha, List<string> textos)
    {
        var celulas = new Dictionary<(int, int), string>();
        foreach (var c in planilha.Descendants(Ns + "c"))
        {
            var referencia = (string?)c.Attribute("r");
            if (referencia is null) continue;
            var (linha, coluna) = Posicao(referencia);

            var tipo = (string?)c.Attribute("t");
            var v = c.Element(Ns + "v")?.Value;
            string? valor = tipo switch
            {
                "s" => int.TryParse(v, out var i) && i >= 0 && i < textos.Count ? textos[i] : null, // texto compartilhado
                "inlineStr" => c.Element(Ns + "is") is { } inline ? TextoDoElemento(inline) : null,    // texto direto na célula
                "b" => v == "1" ? "VERDADEIRO" : "FALSO",
                "e" => null,                                                                            // erro (#N/D etc.)
                _ => v                                                                                  // número, data ou resultado de fórmula
            };
            if (!string.IsNullOrWhiteSpace(valor))
                celulas[(linha, coluna)] = valor;
        }
        return celulas;
    }

    /// <summary>"C12" → linha 12, coluna 3.</summary>
    private static (int Linha, int Coluna) Posicao(string referencia)
    {
        int coluna = 0, i = 0;
        while (i < referencia.Length && char.IsLetter(referencia[i]))
        {
            coluna = coluna * 26 + (char.ToUpperInvariant(referencia[i]) - 'A' + 1);
            i++;
        }
        int.TryParse(referencia[i..], out var linha);
        return (linha, coluna);
    }

    /// <summary>Deixa um texto fácil de comparar: minúsculo, sem acento e sem espaços sobrando ("Nº do Pedido" → "no do pedido").</summary>
    public static string Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return "";
        var semAcento = new StringBuilder();
        foreach (var ch in texto.Replace('º', 'o').Replace('ª', 'a').Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                semAcento.Append(char.ToLowerInvariant(ch));
        return string.Join(' ', semAcento.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}

/// <summary>Uma aba da planilha: células indexadas por (linha, coluna), começando em 1.</summary>
public class AbaExcel(string nome, Dictionary<(int Linha, int Coluna), string> celulas)
{
    private static readonly CultureInfo PtBR = CultureInfo.GetCultureInfo("pt-BR");

    public string Nome { get; } = nome;
    public int UltimaLinha { get; } = celulas.Count == 0 ? 0 : celulas.Keys.Max(k => k.Linha);

    public string? Texto(int linha, int coluna) =>
        coluna > 0 && celulas.TryGetValue((linha, coluna), out var v) ? v.Trim() : null;

    /// <summary>Número da célula. O Excel grava números com ponto ("2.97"); se alguém digitou texto "R$ 2,97", também entende.</summary>
    public decimal? Numero(int linha, int coluna)
    {
        var t = Texto(linha, coluna);
        if (t is null) return null;
        if (decimal.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) return n;
        var limpo = t.Replace("R$", "").Trim();
        return decimal.TryParse(limpo, NumberStyles.Number, PtBR, out n) ? n : null;
    }

    /// <summary>
    /// Data da célula. O Excel guarda datas como número de dias desde 30/12/1899 (ex.: 45679 = 22/01/2025).
    /// Se a data foi digitada como texto ("22/01/2025"), também entende.
    /// </summary>
    public DateTime? Data(int linha, int coluna)
    {
        var t = Texto(linha, coluna);
        if (t is null) return null;
        if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial) && serial is > 1 and < 2958466)
            return DateTime.FromOADate(serial).Date;
        return DateTime.TryParse(t, PtBR, DateTimeStyles.None, out var d) ? d.Date : null;
    }

    /// <summary>
    /// Procura, nas primeiras linhas, a linha de cabeçalho que tem todos os títulos pedidos
    /// (comparando o começo do título, sem acento). Devolve a linha ou 0.
    /// </summary>
    public int AcharCabecalho(params string[] titulosObrigatorios)
    {
        for (var linha = 1; linha <= Math.Min(UltimaLinha, 15); linha++)
            if (titulosObrigatorios.All(t => Coluna(linha, t) > 0))
                return linha;
        return 0;
    }

    /// <summary>Número da coluna cujo título (na linha do cabeçalho) começa com o texto informado. 0 = não achou.</summary>
    public int Coluna(int linhaCabecalho, string comecoDoTitulo)
    {
        var procurado = LeitorExcel.Normalizar(comecoDoTitulo);
        return celulas
            .Where(c => c.Key.Linha == linhaCabecalho && LeitorExcel.Normalizar(c.Value).StartsWith(procurado))
            .Select(c => c.Key.Coluna)
            .DefaultIfEmpty(0)
            .Min(); // se houver dois títulos parecidos, fica o mais à esquerda
    }
}
