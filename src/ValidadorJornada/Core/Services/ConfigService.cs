using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using ValidadorJornada.Core.Helpers;
using ValidadorJornada.Core.Models;

namespace ValidadorJornada.Core.Services
{
    public class ConfigService
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        private readonly string _configDistribuida;
        private readonly string _configLegada;
        private readonly string _configUsuario;
        private readonly object _lockObject = new();
        private JornadaConfig? _cachedConfig;

        public ConfigService() : this(
            AppDomain.CurrentDomain.BaseDirectory,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ValidadorJornada"))
        {
        }

        public ConfigService(string baseDirectory, string configDirectory)
        {
            _configDistribuida = Path.Combine(baseDirectory, "Resources", "config.json");
            _configLegada = Path.Combine(baseDirectory, "config.json");
            _configUsuario = Path.Combine(configDirectory, "regras-jornadas.json");
        }

        public string? AvisoCarregamento { get; private set; }

        public JornadaConfig LoadConfig()
        {
            lock (_lockObject)
            {
                if (_cachedConfig != null)
                    return _cachedConfig;

                if (File.Exists(_configUsuario))
                {
                    try
                    {
                        return _cachedConfig = LerConfiguracao(_configUsuario, validarDuracoesAtivas: true);
                    }
                    catch (InvalidOperationException ex)
                    {
                        AvisoCarregamento = $"As regras salvas não puderam ser carregadas. A configuração da instalação está em uso.\n\n{ex.Message}";
                    }
                }

                if (File.Exists(_configLegada))
                {
                    var config = LerConfiguracao(_configLegada);
                    var jornadaNova = LoadDefaultConfig().Jornadas.FirstOrDefault(jornada => jornada.DuracaoMinutos == 504);
                    if (jornadaNova != null && !config.Jornadas.Any(jornada => jornada.DuracaoMinutos == 504))
                        config.Jornadas.Add(jornadaNova);

                    return _cachedConfig = config;
                }

                return _cachedConfig = LoadDefaultConfig();
            }
        }

        public JornadaConfig LoadDefaultConfig() =>
            LerConfiguracao(File.Exists(_configDistribuida) ? _configDistribuida : _configLegada);

        private static JornadaConfig LerConfiguracao(string caminho, bool validarDuracoesAtivas = false)
        {
            try
            {
                var config = JsonSerializer.Deserialize<JornadaConfig>(File.ReadAllText(caminho), JsonOptions)
                    ?? throw new InvalidOperationException("O arquivo não contém uma configuração.");

                // Instalações anteriores usavam o padrão quando esses valores eram zero.
                if (!validarDuracoesAtivas)
                {
                    if (config.InterjornadaMinimaMinutos <= 0)
                        config.InterjornadaMinimaMinutos = 660;
                    if (config.PeriodoMaximoSemIntervaloMinutos <= 0)
                        config.PeriodoMaximoSemIntervaloMinutos = 240;
                    if (config.CacheHistoricoMinutos <= 0)
                        config.CacheHistoricoMinutos = 30;
                }

                ValidarConfiguracao(config, validarDuracoesAtivas);
                return config;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
            {
                throw new InvalidOperationException($"Erro ao ler as regras de {Path.GetFileName(caminho)}.\n{ex.Message}", ex);
            }
        }

        private static void ValidarConfiguracao(JornadaConfig config, bool validarDuracoesAtivas)
        {
            if (config.Jornadas == null || config.Jornadas.Count == 0)
                throw new InvalidOperationException("Cadastre pelo menos uma jornada.");

            if (!double.IsFinite(config.PeriodoMaximoHoras) || config.PeriodoMaximoHoras <= 0 || config.PeriodoMaximoHoras > 24)
                throw new InvalidOperationException("A janela total deve ser maior que 0 e de até 24 horas.");

            if (config.InterjornadaMinimaMinutos is <= 0 or > 1440 ||
                config.PeriodoMaximoSemIntervaloMinutos is <= 0 or > 1440 ||
                config.LimiteDiarioMinutos is <= 0 or > 1440)
            {
                throw new InvalidOperationException("Os limites e o descanso mínimo devem estar entre 1 e 1.440 minutos.");
            }

            var duracoesAtivas = new HashSet<int>();
            foreach (var jornada in config.Jornadas)
            {
                if (jornada == null || string.IsNullOrWhiteSpace(jornada.Nome))
                    throw new InvalidOperationException("Preencha o nome de todas as jornadas.");

                if (jornada.DuracaoMinutos is <= 0 or >= 1440)
                    throw new InvalidOperationException($"A jornada '{jornada.Nome}' deve durar de 00:01 a 23:59.");

                if (validarDuracoesAtivas && jornada.Ativa && !duracoesAtivas.Add(jornada.DuracaoMinutos))
                    throw new InvalidOperationException($"Já existe uma jornada ativa com a duração de '{jornada.Nome}'.");

                if (jornada.HorasSemanais < 0 || jornada.HorasMensais < 0 ||
                    jornada.IntervaloMin < 0 || jornada.IntervaloMax < 0)
                {
                    throw new InvalidOperationException($"Informe horas e intervalos iguais ou maiores que zero em '{jornada.Nome}'.");
                }

                if (jornada.IntervaloMax > 0 && jornada.IntervaloMin > jornada.IntervaloMax)
                    throw new InvalidOperationException($"Em '{jornada.Nome}', o intervalo mínimo é maior que o máximo.");

                if (jornada.PeriodoMaximoSemIntervaloMinutos is <= 0 or > 1440 ||
                    jornada.PeriodoMaximoTotalMinutos is <= 0 or > 1440)
                {
                    throw new InvalidOperationException($"Os limites de '{jornada.Nome}' devem estar entre 1 e 1.440 minutos.");
                }

                jornada.DiasValidos ??= new List<string>();
            }
        }

        public void LimparCache()
        {
            lock (_lockObject)
            {
                _cachedConfig = null;
                AvisoCarregamento = null;
            }
        }

        public void SaveConfig(JornadaConfig config)
        {
            lock (_lockObject)
            {
                ValidarConfiguracao(config, validarDuracoesAtivas: true);
                var novoConfig = config.CriarCopia();
                try
                {
                    JsonFileHelper.SaveAtomically(_configUsuario, novoConfig, JsonOptions);
                    _cachedConfig = novoConfig;
                    AvisoCarregamento = null;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    throw new InvalidOperationException($"Não foi possível salvar as regras de jornada.\n{ex.Message}", ex);
                }
            }
        }
    }
}
