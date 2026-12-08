using System.IO.Compression;
using System.Security;
using System.Text;

namespace DaniGestao.Tests.Apoio;

/// <summary>
/// Monta uma planilha .xlsx de verdade, na memória, para testar a importação.
/// Um .xlsx é um .zip com XML dentro; aqui criamos só o mínimo que o LeitorExcel lê:
/// a lista de abas (workbook.xml + rels) e as células de cada aba (textos "inline" e números).
/// </summary>
public class PlanilhaDeTeste
{
    private readonly List<(string Nome, List<object?[]> Linhas)> abas = [];

    /// <summary>Acrescenta uma aba. Cada linha é um vetor de células (string, número, DateTime ou null).</summary>
    public PlanilhaDeTeste Aba(string nome, params object?[][] linhas)
    {
        abas.Add((nome, linhas.ToList()));
        return this;
    }

    public MemoryStream Gerar()
    {
        var memoria = new MemoryStream();
        using (var zip = new ZipArchive(memoria, ZipArchiveMode.Create, leaveOpen: true))
        {
            var sheets = new StringBuilder();
            var rels = new StringBuilder();
            for (var i = 0; i < abas.Count; i++)
            {
                sheets.Append($"""<sheet name="{SecurityElement.Escape(abas[i].Nome)}" sheetId="{i + 1}" r:id="rId{i + 1}"/>""");
                rels.Append($"""<Relationship Id="rId{i + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet{i + 1}.xml"/>""");
                Escrever(zip, $"xl/worksheets/sheet{i + 1}.xml", XmlDaAba(abas[i].Linhas));
            }

            Escrever(zip, "xl/workbook.xml",
                $"""<?xml version="1.0" encoding="UTF-8"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets>{sheets}</sheets></workbook>""");
            Escrever(zip, "xl/_rels/workbook.xml.rels",
                $"""<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">{rels}</Relationships>""");
        }
        memoria.Position = 0;
        return memoria;
    }

    private static string XmlDaAba(List<object?[]> linhas)
    {
        var xml = new StringBuilder("""<?xml version="1.0" encoding="UTF-8"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>""");
        for (var l = 0; l < linhas.Count; l++)
        {
            xml.Append($"""<row r="{l + 1}">""");
            for (var c = 0; c < linhas[l].Length; c++)
            {
                var referencia = $"{(char)('A' + c)}{l + 1}";
                switch (linhas[l][c])
                {
                    case null:
                        break;
                    case string texto:
                        xml.Append($"""<c r="{referencia}" t="inlineStr"><is><t>{SecurityElement.Escape(texto)}</t></is></c>""");
                        break;
                    case DateTime data: // o Excel guarda data como número de dias desde 30/12/1899
                        xml.Append($"""<c r="{referencia}"><v>{data.ToOADate().ToString(System.Globalization.CultureInfo.InvariantCulture)}</v></c>""");
                        break;
                    case IFormattable numero:
                        xml.Append($"""<c r="{referencia}"><v>{numero.ToString(null, System.Globalization.CultureInfo.InvariantCulture)}</v></c>""");
                        break;
                }
            }
            xml.Append("</row>");
        }
        return xml.Append("</sheetData></worksheet>").ToString();
    }

    private static void Escrever(ZipArchive zip, string caminho, string conteudo)
    {
        using var escritor = new StreamWriter(zip.CreateEntry(caminho).Open(), new UTF8Encoding(false));
        escritor.Write(conteudo);
    }
}
