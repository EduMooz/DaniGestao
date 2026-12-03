using System.Collections.Specialized;

namespace DaniGestao.Servicos;

/// <summary>
/// Coloca um ARQUIVO na área de transferência do Windows, igual a clicar com o botão direito
/// num arquivo no Explorador e escolher "Copiar". Depois é só dar Ctrl+V na conversa do
/// WhatsApp (Desktop ou Web) que o arquivo vai anexado.
/// </summary>
public static class AreaDeTransferencia
{
    /// <summary>Copia o arquivo. Devolve false se não conseguiu (ex.: outro programa segurando a área de transferência).</summary>
    public static bool CopiarArquivo(string caminho)
    {
        var copiou = false;

        // A área de transferência do Windows só funciona numa thread "STA" (regra antiga do Windows/COM).
        // O servidor web roda em threads comuns, então criamos uma thread STA só para isso.
        var thread = new Thread(() =>
        {
            for (var tentativa = 0; tentativa < 5 && !copiou; tentativa++)
            {
                try
                {
                    // SetFileDropList = lista de arquivos "copiados" (formato que o Explorador usa).
                    // Ele já pede ao Windows para guardar os dados, então continuam lá depois que esta thread termina.
                    System.Windows.Forms.Clipboard.SetFileDropList(new StringCollection { caminho });
                    copiou = true;
                }
                catch (System.Runtime.InteropServices.ExternalException)
                {
                    Thread.Sleep(100); // outro programa está usando a área de transferência: tenta de novo
                }
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join(TimeSpan.FromSeconds(5));
        return copiou;
    }
}
