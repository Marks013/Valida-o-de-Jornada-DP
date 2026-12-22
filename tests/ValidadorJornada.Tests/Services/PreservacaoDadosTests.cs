using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ValidadorJornada.Core.Services;

namespace ValidadorJornada.Tests.Services
{
    [TestClass]
    public class PreservacaoDadosTests
    {
        private DirectoryInfo _pasta = null!;

        [TestInitialize]
        public void Setup() => _pasta = Directory.CreateTempSubdirectory("jornada-dados-");

        [TestCleanup]
        public void Cleanup() => _pasta.Delete(recursive: true);

        [TestMethod]
        public void ImportarJson_NormalizaHorariosComEspacosExtras()
        {
            var arquivo = Path.Combine(_pasta.FullName, "importar.json");
            File.WriteAllText(arquivo, "{ \" 08:00   12:00 \": \" J400 \" }");
            using var service = new CodigoService(Path.Combine(_pasta.FullName, "dados"));

            var resultado = service.ImportarArquivo(arquivo);

            Assert.AreEqual(1, resultado.LinhasProcessadas);
            Assert.AreEqual("J400", service.BuscarCodigo("08:00 12:00"));
        }

        [TestMethod]
        public void ImportarJsonInvalido_PreservaArquivoDoUsuario()
        {
            var arquivo = Path.Combine(_pasta.FullName, "importar.json");
            File.WriteAllText(arquivo, "{ invalido");
            using var service = new CodigoService(Path.Combine(_pasta.FullName, "dados"));

            Assert.ThrowsException<InvalidOperationException>(() => service.ImportarArquivo(arquivo));

            Assert.AreEqual("{ invalido", File.ReadAllText(arquivo));
        }

        [TestMethod]
        public void SalvarCodigo_ComArquivoBloqueado_NaoPerdeCodigosExistentes()
        {
            var dados = Path.Combine(_pasta.FullName, "codigos.json");
            using (var inicial = new CodigoService(_pasta.FullName))
                inicial.SalvarCodigo("08:00 12:00", "J400");

            using var service = new CodigoService(_pasta.FullName);
            // Permite substituir o arquivo, mas impede a leitura.
            using (File.Open(dados, FileMode.Open, FileAccess.ReadWrite, FileShare.Delete))
                Assert.ThrowsException<InvalidOperationException>(() => service.SalvarCodigo("13:00 17:00", "J401"));

            Assert.AreEqual("J400", service.BuscarCodigo("08:00 12:00"));
        }
    }
}
