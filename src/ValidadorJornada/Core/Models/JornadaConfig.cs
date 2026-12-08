using System.Collections.Generic;
using System.Linq;

namespace ValidadorJornada.Core.Models
{
    public class JornadaConfig
    {
        public List<Jornada> Jornadas { get; set; } = new();
        public double PeriodoMaximoHoras { get; set; }
        public int InterjornadaMinimaMinutos { get; set; } = 660;
        public int PeriodoMaximoSemIntervaloMinutos { get; set; } = 240;
        public int LimiteDiarioMinutos { get; set; } = 600;
        public bool ValidarPeriodos { get; set; } = true;
        public bool ValidarPeriodoTotal { get; set; } = true;
        public bool ValidarIntervalos { get; set; } = true;
        public bool ValidarLimiteDiario { get; set; } = true;
        public bool ValidarInterjornada { get; set; } = true;
        public int CacheHistoricoMinutos { get; set; } = 30;
        public bool SkipHeadersOnImport { get; set; } = true;

        public JornadaConfig CriarCopia()
        {
            var copia = (JornadaConfig)MemberwiseClone();
            copia.Jornadas = Jornadas.Select(jornada => jornada.CriarCopia()).ToList();
            return copia;
        }

        internal Jornada? BuscarJornadaAtiva(int duracaoMinutos) =>
            Jornadas.FirstOrDefault(jornada => jornada.Ativa && jornada.DuracaoMinutos == duracaoMinutos);

        internal int ObterLimitePeriodo(Jornada? jornada) =>
            jornada?.PeriodoMaximoSemIntervaloMinutos ?? PeriodoMaximoSemIntervaloMinutos;

        internal double ObterLimitePeriodoTotalHoras(Jornada? jornada) =>
            jornada?.PeriodoMaximoTotalMinutos is int minutos ? minutos / 60.0 : PeriodoMaximoHoras;
    }
}
