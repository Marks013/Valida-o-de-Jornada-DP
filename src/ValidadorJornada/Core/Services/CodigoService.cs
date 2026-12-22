using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using ValidadorJornada.Core.Helpers;

namespace ValidadorJornada.Core.Services
{
    public class CodigoService : IDisposable
    {
        private readonly string _codigosPath;
        private Dictionary<string, string>? _cacheCodigos;
        private readonly ReaderWriterLockSlim _lock = new ReaderWriterLockSlim();
        private readonly bool _skipHeaders;
        private bool _disposed = false;

        public CodigoService(bool skipHeaders = true) : this(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ValidadorJornada"),
            skipHeaders)
        {
        }

        public CodigoService(string appFolder, bool skipHeaders = true)
        {
            _skipHeaders = skipHeaders;
            Directory.CreateDirectory(appFolder);
            _codigosPath = Path.Combine(appFolder, "codigos.json");
        }

        public string? BuscarCodigo(string horarios)
        {
            if (_disposed) return null;
            
            if (!_lock.TryEnterReadLock(1000))
                return null;
                
            try
            {
                var codigos = CarregarCodigos();
                var horarioNormalizado = HorarioNormalizer.Normalizar(horarios);
                
                if (codigos.TryGetValue(horarioNormalizado, out var codigo))
                {
                    return string.IsNullOrWhiteSpace(codigo) ? null : codigo;
                }
                
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erro ao buscar código: {ex.Message}");
                return null;
            }
            finally
            {
                if (_lock.IsReadLockHeld)
                    _lock.ExitReadLock();
            }
        }

        public void SalvarCodigo(string horarios, string codigo)
        {
            if (_disposed) return;
            
            if (!_lock.TryEnterWriteLock(1000))
                return;
                
            try
            {
                var codigos = new Dictionary<string, string>(CarregarCodigos());
                var horarioNormalizado = HorarioNormalizer.Normalizar(horarios);
                
                if (string.IsNullOrWhiteSpace(codigo))
                {
                    codigos.Remove(horarioNormalizado);
                }
                else
                {
                    codigos[horarioNormalizado] = codigo;
                }
                
                PersistirCodigos(codigos);
                InvalidarCache();
            }
            finally
            {
                if (_lock.IsWriteLockHeld)
                    _lock.ExitWriteLock();
            }
        }

        public void RemoverCodigo(string horarios)
        {
            if (_disposed) return;
            
            if (!_lock.TryEnterWriteLock(1000))
                return;
                
            try
            {
                var codigos = new Dictionary<string, string>(CarregarCodigos());
                var horarioNormalizado = HorarioNormalizer.Normalizar(horarios);
                
                if (codigos.Remove(horarioNormalizado))
                {
                    PersistirCodigos(codigos);
                    InvalidarCache();
                }
            }
            finally
            {
                if (_lock.IsWriteLockHeld)
                    _lock.ExitWriteLock();
            }
        }

        public bool IsAtivo()
        {
            if (_disposed) return false;
            
            if (!_lock.TryEnterReadLock(1000))
                return false;
                
            try
            {
                return CarregarCodigos().Count > 0;
            }
            finally
            {
                if (_lock.IsReadLockHeld)
                    _lock.ExitReadLock();
            }
        }

        public DateTime? ObterDataAtualizacao()
        {
            try
            {
                return File.Exists(_codigosPath) ? File.GetLastWriteTime(_codigosPath) : null;
            }
            catch
            {
                return null;
            }
        }

        public int ObterTotalCodigos()
        {
            if (_disposed) return 0;
            
            if (!_lock.TryEnterReadLock(1000))
                return 0;
                
            try
            {
                return CarregarCodigos().Count;
            }
            finally
            {
                if (_lock.IsReadLockHeld)
                    _lock.ExitReadLock();
            }
        }

        public void SetAtivo(bool ativo)
        {
            if (_disposed) return;
            
            if (!_lock.TryEnterWriteLock(1000))
                return;
                
            try
            {
                if (!ativo)
                {
                    PersistirCodigos(new Dictionary<string, string>());
                    InvalidarCache();
                }
            }
            finally
            {
                if (_lock.IsWriteLockHeld)
                    _lock.ExitWriteLock();
            }
        }

        public ImportResult ImportarArquivo(string caminhoArquivo) =>
            ImportarArquivo(caminhoArquivo, CancellationToken.None);

        public ImportResult ImportarArquivo(string caminhoArquivo, CancellationToken cancelamento)
        {
            cancelamento.ThrowIfCancellationRequested();
            var result = new ImportResult();
            
            if (_disposed)
            {
                result.Mensagem = "Serviço foi finalizado";
                return result;
            }
            
            if (!File.Exists(caminhoArquivo))
                throw new FileNotFoundException("Arquivo não encontrado");

            var extensao = Path.GetExtension(caminhoArquivo).ToLower();
            Dictionary<string, string> codigosImportados;

            switch (extensao)
            {
                case ".xlsx":
                case ".xls":
                    codigosImportados = ImportarExcel(caminhoArquivo, result, cancelamento);
                    break;
                case ".csv":
                    codigosImportados = ImportarCsv(caminhoArquivo, result, cancelamento);
                    break;
                case ".json":
                    codigosImportados = ImportarJson(caminhoArquivo, result, cancelamento);
                    break;
                default:
                    throw new InvalidOperationException("Formato não suportado. Use .xlsx, .xls, .csv ou .json");
            }

            cancelamento.ThrowIfCancellationRequested();
            if (codigosImportados == null || codigosImportados.Count == 0)
                throw new InvalidOperationException("Nenhum código encontrado no arquivo");

            if (!_lock.TryEnterWriteLock(2000))
            {
                result.Mensagem = "Timeout ao obter lock para importação";
                return result;
            }
            
            try
            {
                var codigosAtuais = new Dictionary<string, string>(CarregarCodigos());
                foreach (var item in codigosImportados)
                {
                    cancelamento.ThrowIfCancellationRequested();
                    codigosAtuais[item.Key] = item.Value;
                }

                cancelamento.ThrowIfCancellationRequested();
                PersistirCodigos(codigosAtuais);
                
                result.TotalImportado = codigosImportados.Count;
                result.Sucesso = true;
            }
            finally
            {
                if (_lock.IsWriteLockHeld)
                    _lock.ExitWriteLock();
            }
            
            return result;
        }

        private Dictionary<string, string> CarregarCodigos()
        {
            if (_cacheCodigos != null)
                return _cacheCodigos;

            // ✅ REFATORADO: Usa JsonFileHelper
            _cacheCodigos = JsonFileHelper.Load<Dictionary<string, string>>(_codigosPath) 
                ?? new Dictionary<string, string>();
            
            return _cacheCodigos;
        }

        private void PersistirCodigos(Dictionary<string, string> codigos)
        {
            // ✅ REFATORADO: Usa JsonFileHelper
            JsonFileHelper.Save(_codigosPath, codigos);
            _cacheCodigos = codigos;
        }

        private Dictionary<string, string> ImportarExcel(
            string caminhoArquivo, ImportResult result, CancellationToken cancelamento)
        {
            var codigos = new Dictionary<string, string>();
            
            try
            {
                var dados = ExcelHelper.LerArquivo(caminhoArquivo, _skipHeaders);
                result.TotalLinhas = dados.Count;
                
                foreach (var (codigo, horarios) in dados)
                {
                    cancelamento.ThrowIfCancellationRequested();
                    if (!string.IsNullOrWhiteSpace(codigo) && !string.IsNullOrWhiteSpace(horarios))
                    {
                        var horarioNormalizado = HorarioNormalizer.Normalizar(horarios);
                        codigos[horarioNormalizado] = codigo.Trim();
                        result.LinhasProcessadas++;
                    }
                }

                return codigos;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                throw new InvalidOperationException($"Erro ao ler Excel: {ex.Message}", ex);
            }
        }

        private Dictionary<string, string> ImportarCsv(
            string caminhoArquivo, ImportResult result, CancellationToken cancelamento)
        {
            var codigos = new Dictionary<string, string>();
            foreach (var linha in File.ReadLines(caminhoArquivo, System.Text.Encoding.UTF8))
            {
                cancelamento.ThrowIfCancellationRequested();
                result.TotalLinhas++;
                if (_skipHeaders && result.TotalLinhas == 1)
                    continue;

                if (string.IsNullOrWhiteSpace(linha))
                    continue;

                var partes = linha.Split(new[] { ',', ';', '\t' }, 2);
                
                if (partes.Length == 2)
                {
                    var codigo = partes[0].Trim().Trim('"');
                    var horarios = partes[1].Trim().Trim('"');
                    
                    if (!string.IsNullOrWhiteSpace(codigo) && !string.IsNullOrWhiteSpace(horarios))
                    {
                        var horarioNormalizado = HorarioNormalizer.Normalizar(horarios);
                        codigos[horarioNormalizado] = codigo;
                        result.LinhasProcessadas++;
                    }
                }
            }

            return codigos;
        }

        private static Dictionary<string, string> ImportarJson(
            string caminhoArquivo, ImportResult result, CancellationToken cancelamento)
        {
            // O arquivo é do usuário: um JSON inválido gera erro e permanece intacto.
            Dictionary<string, string?> dados;
            try
            {
                dados = JsonSerializer.Deserialize<Dictionary<string, string?>>(File.ReadAllText(caminhoArquivo)) ?? new();
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException($"Erro ao ler JSON: {ex.Message}", ex);
            }

            result.TotalLinhas = dados.Count;
            var codigos = new Dictionary<string, string>();
            foreach (var (horarios, codigo) in dados)
            {
                cancelamento.ThrowIfCancellationRequested();
                if (string.IsNullOrWhiteSpace(horarios) || string.IsNullOrWhiteSpace(codigo))
                    continue;

                codigos[HorarioNormalizer.Normalizar(horarios)] = codigo.Trim();
                result.LinhasProcessadas++;
            }

            return codigos;
        }

        private void InvalidarCache()
        {
            _cacheCodigos = null;
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed) return;

            if (disposing)
            {
                try
                {
                    _lock?.Dispose();
                }
                catch { }
            }

            _disposed = true;
        }

        ~CodigoService()
        {
            Dispose(false);
        }
    }

    public class ImportResult
    {
        public bool Sucesso { get; set; }
        public int TotalLinhas { get; set; }
        public int LinhasProcessadas { get; set; }
        public int TotalImportado { get; set; }
        public string? Mensagem { get; set; }
    }
}
