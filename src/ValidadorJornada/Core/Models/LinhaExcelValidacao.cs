using System.Collections.Generic;

namespace ValidadorJornada.Core.Models
{
    public class LinhaExcelValidacao
    {
        public const string RotuloNaoSubordinadoHorario = "NÃO SUBORNIDADO Á HORÁRIO";

        public int NumeroLinha { get; set; }
        public string? Matricula { get; set; }
        public string? Nome { get; set; }
        public string? Cargo { get; set; }
        public List<string> Horarios { get; set; } = new();
        public string HorariosOriginais { get; set; } = string.Empty;
        public bool NaoSubordinadoHorario { get; set; }
        public bool LinhaSabado { get; set; }
        public int? JornadaReferenciaMinutos { get; set; }
        public ValidationResult? Resultado { get; set; }
        public bool TemErro => Resultado?.Valido == false;
        public bool TemAviso => Resultado?.Valido == true && !string.IsNullOrEmpty(Resultado?.Mensagem) && Resultado.Mensagem.Contains("⚠️");
        
        public string IdentificacaoColaborador
        {
            get
            {
                var matricula = Matricula?.Trim();
                var nome = Nome?.Trim();

                if (!string.IsNullOrWhiteSpace(matricula) && !string.IsNullOrWhiteSpace(nome))
                    return $"{matricula} - {nome}";

                if (!string.IsNullOrWhiteSpace(nome))
                    return nome;

                return matricula ?? string.Empty;
            }
        }

        public string JornadaCompleta => NaoSubordinadoHorario
            ? RotuloNaoSubordinadoHorario
            : string.Join(" - ", Horarios);
        
        public string TipoErro
        {
            get
            {
                if (Resultado == null || Resultado.Valido) return string.Empty;
                return Resultado.Mensagem ?? "Erro desconhecido";
            }
        }
    }
}
