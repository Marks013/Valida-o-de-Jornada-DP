using System.Collections.Generic;

namespace ValidadorJornada.Core.Models
{
    public class Jornada
    {
        public bool Ativa { get; set; } = true;
        public bool AceitaSabado { get; set; } = true;
        public int DuracaoMinutos { get; set; }
        public string Nome { get; set; } = string.Empty;
        public int HorasSemanais { get; set; }
        public int HorasMensais { get; set; }
        public int IntervaloMin { get; set; }
        public int IntervaloMax { get; set; }
        public int? PeriodoMaximoSemIntervaloMinutos { get; set; }
        public int? PeriodoMaximoTotalMinutos { get; set; }
        public List<string> DiasValidos { get; set; } = new();

        internal Jornada CriarCopia()
        {
            var copia = (Jornada)MemberwiseClone();
            copia.DiasValidos = new List<string>(DiasValidos);
            return copia;
        }
    }
}
