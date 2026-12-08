using System;
using System.Linq;
using ValidadorJornada.Core.Models;
using ValidadorJornada.Core.Helpers;

namespace ValidadorJornada.Core.Services
{
    public class ValidacaoLoteJornadaValidator
    {
        private readonly JornadaConfig _config;
        private readonly CodigoService _codigoService;
        private ValidacaoLoteConfig _validacaoConfig;

        public ValidacaoLoteJornadaValidator(JornadaConfig config, CodigoService codigoService)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _codigoService = codigoService ?? throw new ArgumentNullException(nameof(codigoService));
            
            _validacaoConfig = new ValidacaoLoteConfig
            {
                ValidarPeriodos = true,
                ValidarJornada = true,
                ValidarIntervalos = true,
                UsarHorariosAgrupados = false
            };
        }

        public void ConfigurarValidacao(ValidacaoLoteConfig validacaoConfig)
        {
            _validacaoConfig = validacaoConfig ?? throw new ArgumentNullException(nameof(validacaoConfig));
        }

        public ValidationResult ValidarHorariosArray(
            string[] horariosArray,
            bool linhaSabado = false,
            int? jornadaReferenciaMinutos = null)
        {
            if (horariosArray == null || horariosArray.Length == 0)
                return CriarErro("Nenhum horário fornecido");
            
            var horariosLimpos = horariosArray
                .Where(h => !string.IsNullOrWhiteSpace(h) && h != "00:00")
                .ToArray();
            
            if (horariosLimpos.Length == 0)
                return CriarErro("Nenhum horário válido");
            
            var resultado = horariosLimpos.Length switch
            {
                2 => ValidarJornadaSimples(horariosLimpos),
                4 => ValidarJornadaComIntervalo(horariosLimpos),
                _ => CriarErro($"Quantidade inválida de horários: {horariosLimpos.Length}")
            };

            return ValidarRegraSabado(resultado, linhaSabado, jornadaReferenciaMinutos);
        }

        private ValidationResult ValidarRegraSabado(
            ValidationResult resultado,
            bool linhaSabado,
            int? jornadaReferenciaMinutos)
        {
            if (!linhaSabado || !resultado.Valido ||
                !TimeHelper.TryParseHorario(resultado.DuracaoCalculada, out var duracao))
                return resultado;

            var duracaoSabado = (int)duracao.TotalMinutes;
            if (_validacaoConfig.ValidarJornada && _config.BuscarJornadaAtiva(duracaoSabado)?.AceitaSabado == false)
                return CriarErro($"Jornada de {resultado.DuracaoCalculada} não permitida no sábado");

            if (jornadaReferenciaMinutos == null)
                return resultado;

            var duracaoEsperada = jornadaReferenciaMinutos.Value == 480
                ? 240
                : jornadaReferenciaMinutos.Value;

            if (duracaoSabado == duracaoEsperada)
                return resultado;

            return CriarErro(
                $"Sábado deve ter jornada de {TimeHelper.FormatarDuracao(duracaoEsperada)} " +
                $"quando a jornada principal é {TimeHelper.FormatarDuracao(jornadaReferenciaMinutos.Value)}. " +
                $"Encontrado: {resultado.DuracaoCalculada}");
        }

        private ValidationResult ValidarJornadaSimples(string[] horarios)
        {
            if (!TimeHelper.TryParseHorario(horarios[0], out var inicio) || 
                !TimeHelper.TryParseHorario(horarios[1], out var fim))
                return CriarErro("Formato inválido");

            if (inicio >= fim)
                return CriarErro("Horário inicial ≥ final");

            var duracaoMin = TimeHelper.CalcularDuracaoMinutos(inicio, fim);
            var jornada = _config.BuscarJornadaAtiva(duracaoMin);
            
            if (_validacaoConfig.ValidarJornada)
            {
                if (_config.ValidarLimiteDiario && duracaoMin > _config.LimiteDiarioMinutos)
                    return CriarErro($"Duração excede {TimeHelper.FormatarTempoLegivel(_config.LimiteDiarioMinutos)}: {TimeHelper.FormatarDuracao(duracaoMin)}");

                if (jornada == null)
                    return CriarErro($"Duração não válida: {TimeHelper.FormatarDuracao(duracaoMin)}");

                if (_config.ValidarIntervalos && _validacaoConfig.ValidarIntervalos && jornada.IntervaloMin > 0)
                    return CriarErro("Jornada requer intervalo (4 horários)");
            }

            return CriarSucesso(jornada, duracaoMin, null, string.Join(" ", horarios));
        }

        private ValidationResult ValidarJornadaComIntervalo(string[] horarios)
        {
            if (!TimeHelper.TryParseHorario(horarios[0], out var h1Ini) || 
                !TimeHelper.TryParseHorario(horarios[1], out var h1Fim) ||
                !TimeHelper.TryParseHorario(horarios[2], out var h2Ini) || 
                !TimeHelper.TryParseHorario(horarios[3], out var h2Fim))
                return CriarErro("Formato inválido");

            if (!TimeHelper.ValidarOrdemCrescente(h1Ini, h1Fim, h2Ini, h2Fim))
                return CriarErro("Horários fora de ordem");

            var duracao1 = TimeHelper.CalcularDuracaoMinutos(h1Ini, h1Fim);
            var intervalo = TimeHelper.CalcularDuracaoMinutos(h1Fim, h2Ini);
            var duracao2 = TimeHelper.CalcularDuracaoMinutos(h2Ini, h2Fim);
            var duracaoTotal = duracao1 + duracao2;
            var erros = new System.Collections.Generic.List<string>();
            var jornada = _config.BuscarJornadaAtiva(duracaoTotal);

            if (_validacaoConfig.ValidarPeriodos && _config.ValidarPeriodos)
            {
                var limitePeriodo = _config.ObterLimitePeriodo(jornada);
                if (duracao1 > limitePeriodo)
                    erros.Add($"1º período > {TimeHelper.FormatarDuracao(limitePeriodo)}: {TimeHelper.FormatarDuracao(duracao1)}");

                if (duracao2 > limitePeriodo)
                    erros.Add($"2º período > {TimeHelper.FormatarDuracao(limitePeriodo)}: {TimeHelper.FormatarDuracao(duracao2)}");
            }

            if (_validacaoConfig.ValidarPeriodos && _config.ValidarPeriodoTotal)
            {
                var limiteTotal = _config.ObterLimitePeriodoTotalHoras(jornada);
                var periodoTotal = duracaoTotal + intervalo;
                if (periodoTotal / 60.0 > limiteTotal)
                    erros.Add($"Período total > {TimeHelper.FormatarDuracao((int)Math.Round(limiteTotal * 60))}: {TimeHelper.FormatarDuracao(periodoTotal)}");
            }

            if (_validacaoConfig.ValidarJornada && _config.ValidarLimiteDiario && duracaoTotal > _config.LimiteDiarioMinutos)
                erros.Add($"Duração excede {TimeHelper.FormatarTempoLegivel(_config.LimiteDiarioMinutos)}: {TimeHelper.FormatarDuracao(duracaoTotal)}");
            
            // Valida se jornada é obrigatória
            if (_validacaoConfig.ValidarJornada && jornada == null)
            {
                erros.Add($"Duração não válida: {TimeHelper.FormatarDuracao(duracaoTotal)}");
            }

            // Valida intervalos (apenas se jornada foi encontrada)
            if (_config.ValidarIntervalos && _validacaoConfig.ValidarIntervalos && jornada != null)
            {
                if (intervalo < jornada.IntervaloMin)
                    erros.Add($"Intervalo < mínimo: {TimeHelper.FormatarDuracao(intervalo)} (mín: {TimeHelper.FormatarDuracao(jornada.IntervaloMin)})");

                if (jornada.IntervaloMax > 0 && intervalo > jornada.IntervaloMax)
                    erros.Add($"Intervalo > máximo: {TimeHelper.FormatarDuracao(intervalo)} (máx: {TimeHelper.FormatarDuracao(jornada.IntervaloMax)})");
            }

            if (erros.Count > 0)
                return CriarErro(string.Join(" | ", erros));

            return CriarSucesso(jornada, duracaoTotal, intervalo, string.Join(" ", horarios));
        }

        private ValidationResult CriarSucesso(Jornada? jornada, int duracaoMin, int? intervalo, string horariosInput)
        {
            var codigo = _codigoService.BuscarCodigo(horariosInput);
            var tipoDia = jornada?.AceitaSabado == false ? "Segunda a Sexta" : DeterminarTipoDia(duracaoMin);

            var mensagem = jornada != null 
                ? $"✅ {jornada.Nome}" + (codigo != null ? $" (Código: {codigo})" : "")
                : $"✅ Duração: {TimeHelper.FormatarDuracao(duracaoMin)}" + (codigo != null ? $" (Código: {codigo})" : "");
            
            return new ValidationResult
            {
                Valido = true,
                Mensagem = mensagem,
                DuracaoCalculada = TimeHelper.FormatarDuracao(duracaoMin),
                TipoDia = tipoDia,
                Codigo = codigo,
                HorasSemanais = jornada?.HorasSemanais ?? 0,
                HorasMensais = jornada?.HorasMensais ?? 0,
                Intervalo = intervalo.HasValue ? TimeHelper.FormatarDuracao(intervalo.Value, formatoLegivel: true) : null
            };
        }

        private ValidationResult CriarErro(string mensagem)
        {
            return new ValidationResult
            {
                Valido = false,
                Mensagem = $"❌ {mensagem}",
                DuracaoCalculada = "00:00"
            };
        }

        private string DeterminarTipoDia(int duracaoMin)
        {
            return duracaoMin switch
            {
                240 => "Segunda a Sábado",
                350 => "Segunda a Sábado",
                440 or 504 => "Segunda a Sábado",
                480 => "Segunda a Sexta",
                _ => "Não especificado"
            };
        }
    }
}
