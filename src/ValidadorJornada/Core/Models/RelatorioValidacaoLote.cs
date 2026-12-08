using System;
using System.Collections.Generic;
using System.Linq;

namespace ValidadorJornada.Core.Models
{
    public class RelatorioValidacaoLote
    {
        public string ArquivoOrigem { get; set; } = string.Empty;
        public string NomePlanilha { get; set; } = string.Empty;
        public int TotalLinhas { get; set; }
        public int Validos { get; set; }
        public int Erros { get; set; }
        public int Avisos { get; set; }
        public bool PlanilhaAtualizada { get; set; }
        public TimeSpan TempoProcessamento { get; set; }
        
        public List<LinhaExcelValidacao> TodasLinhas { get; set; } = new();
        public List<LinhaExcelValidacao> LinhasComErro => TodasLinhas
            .Where(l => l.TemErro)
            .GroupBy(CriarChaveErro)
            .Select(g => g.First())
            .ToList();
        public Dictionary<string, int> JornadasRepetidas { get; set; } = new();

        public int TotalJornadasValidadas => JornadasRepetidas.Values.Sum();
        
        public string ResumoTexto => $"✅ {Validos} | ❌ {Erros} | ⚠️ {Avisos} | Total: {TotalLinhas}";
        
        public double PercentualSucesso => TotalLinhas > 0 ? (Validos * 100.0 / TotalLinhas) : 0;

        private static string CriarChaveErro(LinhaExcelValidacao linha)
        {
            return string.Join("|",
                (linha.Matricula ?? string.Empty).Trim().ToUpperInvariant(),
                (linha.Nome ?? string.Empty).Trim().ToUpperInvariant(),
                linha.JornadaCompleta.Trim(),
                linha.TipoErro.Trim());
        }
    }

    public class ProgressoValidacao
    {
        public int LinhaAtual { get; set; }
        public int TotalLinhas { get; set; }
        public int Validos { get; set; }
        public int Erros { get; set; }
        public int Avisos { get; set; }
        
        public string Mensagem { get; set; } = string.Empty;
    }

    public class ValidacaoLoteConfig
    {
        public bool ValidarPeriodos { get; set; } = true;
        public bool ValidarJornada { get; set; } = true;
        public bool ValidarIntervalos { get; set; } = true;
        public int LinhaInicio { get; set; } = 3;
        public bool UsarHorariosAgrupados { get; set; } = false;
        public int ColunaHorariosAgrupados { get; set; } = 2; // B
    }
}
