using System;
using System.IO;
using System.Text.Json;

namespace ValidadorJornada.Core.Helpers
{
    /// <summary>
    /// Helper centralizado para operações JSON com backup automático
    /// </summary>
    public static class JsonFileHelper
    {
        private static readonly JsonSerializerOptions _readOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private static readonly JsonSerializerOptions _writeOptions = new()
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        /// <summary>
        /// Carrega objeto JSON. Conteúdo corrompido vai para um backup; falhas de acesso
        /// são propagadas para que uma gravação posterior não substitua dados existentes.
        /// </summary>
        public static T? Load<T>(string filePath) where T : class, new()
        {
            try
            {
                if (!File.Exists(filePath))
                    return new T();

                var json = File.ReadAllText(filePath, System.Text.Encoding.UTF8);
                
                if (string.IsNullOrWhiteSpace(json))
                    return new T();

                return JsonSerializer.Deserialize<T>(json, _readOptions) ?? new T();
            }
            catch (JsonException ex)
            {
                LogError(filePath, $"Arquivo corrompido: {ex.Message}");
                BackupCorruptedFile(filePath);
                return new T();
            }
            catch (Exception ex)
            {
                LogError(filePath, $"Erro ao ler: {ex.Message}");
                throw new InvalidOperationException($"Não foi possível ler o arquivo: {filePath}", ex);
            }
        }

        /// <summary>
        /// Salva objeto como JSON
        /// </summary>
        public static void Save<T>(string filePath, T data) where T : class
        {
            try
            {
                SaveAtomically(filePath, data, _writeOptions);
            }
            catch (Exception ex)
            {
                LogError(filePath, $"Erro ao salvar: {ex.Message}");
                throw new InvalidOperationException($"Não foi possível salvar o arquivo: {filePath}", ex);
            }
        }

        internal static void SaveAtomically<T>(string filePath, T data, JsonSerializerOptions options)
        {
            var destination = Path.GetFullPath(filePath);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            var temporary = $"{destination}.{Guid.NewGuid():N}.tmp";

            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    JsonSerializer.Serialize(stream, data, options);
                    stream.Flush(flushToDisk: true);
                }

                File.Move(temporary, destination, overwrite: true);
            }
            finally
            {
                try { File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        /// <summary>
        /// Cria backup de arquivo corrompido
        /// </summary>
        private static void BackupCorruptedFile(string filePath)
        {
            var backupPath = $"{filePath}.corrupted_{DateTime.Now:yyyyMMddHHmmss}.bak";
            try
            {
                File.Move(filePath, backupPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LogError(filePath, $"Erro ao criar backup: {ex.Message}");
                throw new InvalidOperationException($"O arquivo está corrompido e não pôde ser preservado: {filePath}", ex);
            }
        }

        /// <summary>
        /// Log de erros
        /// </summary>
        private static void LogError(string filePath, string message)
        {
            try
            {
                var logPath = Path.Combine(
                    Path.GetDirectoryName(filePath) ?? "",
                    "errors.log"
                );
                var logEntry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} - {Path.GetFileName(filePath)} - {message}\n";
                File.AppendAllText(logPath, logEntry, System.Text.Encoding.UTF8);
            }
            catch
            {
                System.Diagnostics.Debug.WriteLine(message);
            }
        }
    }
}
