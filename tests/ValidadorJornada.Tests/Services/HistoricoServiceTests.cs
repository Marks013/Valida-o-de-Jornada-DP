using Microsoft.VisualStudio.TestTools.UnitTesting;
using ValidadorJornada.Core.Services;
using ValidadorJornada.Core.Models;
using System;
using System.IO;
using System.Threading.Tasks;

namespace ValidadorJornada.Tests.Services
{
    [TestClass]
    public class HistoricoServiceTests
    {
        private HistoricoService _historicoService = null!;
        private string _testPath = null!;

        [TestInitialize]
        public void Setup()
        {
            _testPath = Path.Combine(Path.GetTempPath(), $"ValidadorJornadaTest_{Guid.NewGuid()}");
            Directory.CreateDirectory(_testPath);
            
            _historicoService = new HistoricoService(_testPath, cacheMinutos: 5);
            
            // CORREÇÃO: Limpa histórico antes de cada teste
            _historicoService.LimparTudo();
        }

        [TestCleanup]
        public void Cleanup()
        {
            _historicoService?.Dispose();
            
            if (Directory.Exists(_testPath))
            {
                Directory.Delete(_testPath, true);
            }
        }

        [TestMethod]
        public void Salvar_NovoItem_AdicionaAoHistorico()
        {
            var resultado = new ValidationResult
            {
                Valido = true,
                Mensagem = "✅ Jornada válida",
                DuracaoCalculada = "08:00"
            };
            var horarios = "08:00 12:00 13:00 17:00";

            _historicoService.Salvar(resultado, horarios);
            var historico = _historicoService.ObterTodos();

            Assert.IsTrue(historico.Count > 0);
            Assert.IsTrue(historico[0].Contains(horarios));
        }

        [TestMethod]
        public void Salvar_ItemDuplicado_SubstituiExistente()
        {
            var resultado1 = new ValidationResult
            {
                Valido = true,
                Mensagem = "✅ Primeira validação",
                DuracaoCalculada = "08:00"
            };
            var resultado2 = new ValidationResult
            {
                Valido = true,
                Mensagem = "✅ Segunda validação",
                DuracaoCalculada = "08:00"
            };
            var horarios = "08:00 12:00 13:00 17:00";

            _historicoService.Salvar(resultado1, horarios);
            _historicoService.Salvar(resultado2, horarios);
            var historico = _historicoService.ObterTodos();

            Assert.AreEqual(1, historico.Count);
            Assert.IsTrue(historico[0].Contains("Segunda validação"));
        }

        [TestMethod]
        public void ObterRecentes_ComVariosItens_RetornaQuantidadeCorreta()
        {
            for (int i = 1; i <= 10; i++)
            {
                var resultado = new ValidationResult
                {
                    Valido = true,
                    Mensagem = $"✅ Validação {i}",
                    DuracaoCalculada = "08:00"
                };
                _historicoService.Salvar(resultado, $"08:00 {12 + i}:00");
                System.Threading.Thread.Sleep(10); // Garante timestamps diferentes
            }

            var recentes = _historicoService.ObterRecentes(5);

            Assert.AreEqual(5, recentes.Count);
        }

        [TestMethod]
        public void LimparTudo_ComItens_RemoveTodos()
        {
            var resultado = new ValidationResult
            {
                Valido = true,
                Mensagem = "✅ Jornada válida",
                DuracaoCalculada = "08:00"
            };
            _historicoService.Salvar(resultado, "08:00 12:00 13:00 17:00");

            _historicoService.LimparTudo();
            var historico = _historicoService.ObterTodos();

            Assert.AreEqual(0, historico.Count);
        }

        [TestMethod]
        public async Task Cache_DentroDoTempo_UsaCache()
        {
            var resultado = new ValidationResult
            {
                Valido = true,
                Mensagem = "✅ Teste cache",
                DuracaoCalculada = "08:00"
            };
            _historicoService.Salvar(resultado, "08:00 17:00");

            var primeiraLeitura = _historicoService.ObterTodos();
            
            var historicoPath = Path.Combine(_testPath, "historico.json");
            Assert.IsTrue(File.Exists(historicoPath));
            File.WriteAllText(historicoPath, "[]");
            
            await Task.Delay(100);
            var segundaLeitura = _historicoService.ObterTodos();

            Assert.AreEqual(primeiraLeitura.Count, segundaLeitura.Count);
        }

        [TestMethod]
        public void Salvar_MaisQue100Itens_MantemApenas100()
        {
            for (int i = 1; i <= 150; i++)
            {
                var resultado = new ValidationResult
                {
                    Valido = true,
                    Mensagem = $"✅ Validação {i}",
                    DuracaoCalculada = "04:00"
                };
                _historicoService.Salvar(resultado, $"{(i % 20):D2}:00 {((i % 20) + 4):D2}:00");
            }
            
            var historico = _historicoService.ObterTodos();

            Assert.IsTrue(historico.Count <= 100);
        }

        [TestMethod]
        public void FormatarHistorico_ComData_FormatoCorreto()
        {
            var resultado = new ValidationResult
            {
                Valido = true,
                Mensagem = "✅ Teste formato",
                DuracaoCalculada = "08:00"
            };
            var horarios = "08:00 17:00";

            _historicoService.Salvar(resultado, horarios);
            var historico = _historicoService.ObterTodos();

            Assert.IsTrue(historico[0].Contains("["));
            Assert.IsTrue(historico[0].Contains("]"));
            Assert.IsTrue(historico[0].Contains(horarios));
            Assert.IsTrue(historico[0].Contains(resultado.Mensagem));
        }
    }
}
