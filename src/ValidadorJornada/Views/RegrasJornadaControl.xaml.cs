using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ValidadorJornada.Core.Helpers;
using ValidadorJornada.Core.Models;
using ValidadorJornada.Core.Services;

namespace ValidadorJornada.Views
{
    public partial class RegrasJornadaControl : UserControl
    {
        private readonly ObservableCollection<JornadaEdicao> _jornadas = new();
        private ConfigService _configService = null!;
        private JornadaConfig _rascunho = null!;

        public RegrasJornadaControl()
        {
            InitializeComponent();
            gridJornadas.ItemsSource = _jornadas;
        }

        internal void Carregar(ConfigService configService)
        {
            _configService = configService;
            Preencher(_configService.LoadConfig().CriarCopia());
            if (_configService.AvisoCarregamento is string aviso)
                Informar(aviso, erro: true);
        }

        private void Preencher(JornadaConfig config)
        {
            gridJornadas.CancelEdit(DataGridEditingUnit.Cell);
            gridJornadas.CancelEdit(DataGridEditingUnit.Row);
            _rascunho = config;
            chkValidarLimiteDiario.IsChecked = config.ValidarLimiteDiario;
            chkValidarPeriodoTotal.IsChecked = config.ValidarPeriodoTotal;
            chkValidarPeriodos.IsChecked = config.ValidarPeriodos;
            chkValidarInterjornada.IsChecked = config.ValidarInterjornada;
            chkValidarIntervalos.IsChecked = config.ValidarIntervalos;

            txtLimiteDiario.Text = config.LimiteDiarioMinutos.ToString(CultureInfo.CurrentCulture);
            txtPeriodoTotal.Text = Math.Round(config.PeriodoMaximoHoras * 60, 0).ToString(CultureInfo.CurrentCulture);
            txtPeriodoTrecho.Text = config.PeriodoMaximoSemIntervaloMinutos.ToString(CultureInfo.CurrentCulture);
            txtInterjornada.Text = config.InterjornadaMinimaMinutos.ToString(CultureInfo.CurrentCulture);

            _jornadas.Clear();
            foreach (var jornada in config.Jornadas)
                _jornadas.Add(new JornadaEdicao(jornada));
        }

        private void SalvarRegras_Click(object sender, RoutedEventArgs e)
        {
            if (!ConfirmarEdicaoAtual())
                return;

            try
            {
                var config = _rascunho.CriarCopia();
                config.ValidarLimiteDiario = chkValidarLimiteDiario.IsChecked == true;
                config.ValidarPeriodoTotal = chkValidarPeriodoTotal.IsChecked == true;
                config.ValidarPeriodos = chkValidarPeriodos.IsChecked == true;
                config.ValidarInterjornada = chkValidarInterjornada.IsChecked == true;
                config.ValidarIntervalos = chkValidarIntervalos.IsChecked == true;
                config.LimiteDiarioMinutos = LerLimite(txtLimiteDiario, "Trabalho no dia");
                config.PeriodoMaximoSemIntervaloMinutos = LerLimite(txtPeriodoTrecho, "Tempo por trecho");
                config.InterjornadaMinimaMinutos = LerLimite(txtInterjornada, "Descanso entre jornadas");
                var minutosJanela = LerLimite(txtPeriodoTotal, "Tempo entre entrada e saída");
                if (minutosJanela != Math.Round(config.PeriodoMaximoHoras * 60, 0))
                    config.PeriodoMaximoHoras = minutosJanela / 60.0;
                config.Jornadas = _jornadas.Select((linha, indice) => linha.LerJornada(indice + 1)).ToList();

                _configService.SaveConfig(config);
                Preencher(config);
                Informar("Regras e jornadas salvas.");
            }
            catch (InvalidOperationException ex)
            {
                Informar(ex.Message, erro: true);
            }
        }

        private static int LerLimite(TextBox campo, string nome)
        {
            if (int.TryParse(campo.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var minutos) &&
                minutos is >= 1 and <= 1440)
            {
                return minutos;
            }

            campo.Focus();
            throw new InvalidOperationException($"{nome} deve estar entre 1 e 1.440 minutos.");
        }

        private void AdicionarJornada_Click(object sender, RoutedEventArgs e)
        {
            if (!ConfirmarEdicaoAtual())
                return;

            var linha = new JornadaEdicao(new Jornada(), nova: true);
            _jornadas.Add(linha);
            gridJornadas.SelectedItem = linha;
            gridJornadas.ScrollIntoView(linha);
            gridJornadas.CurrentCell = new DataGridCellInfo(linha, gridJornadas.Columns[1]);
            gridJornadas.Focus();
            gridJornadas.BeginEdit();
            Informar("Preencha a nova jornada e salve para aplicar.");
        }

        private void RemoverJornada_Click(object sender, RoutedEventArgs e)
        {
            if (gridJornadas.SelectedItem is JornadaEdicao { Nova: true } linha)
            {
                gridJornadas.CancelEdit(DataGridEditingUnit.Cell);
                gridJornadas.CancelEdit(DataGridEditingUnit.Row);
                _jornadas.Remove(linha);
                Informar("Nova jornada removida.");
            }
        }

        private void Jornada_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            btnRemoverNova.IsEnabled = gridJornadas.SelectedItem is JornadaEdicao { Nova: true };
        }

        private bool ConfirmarEdicaoAtual()
        {
            if (gridJornadas.CommitEdit(DataGridEditingUnit.Cell, exitEditingMode: true) &&
                gridJornadas.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true))
            {
                return true;
            }

            Informar("Revise o valor inválido na tabela de jornadas.", erro: true);
            return false;
        }

        private void CarregarPadroes_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var padroes = _configService.LoadDefaultConfig();
                padroes.CacheHistoricoMinutos = _rascunho.CacheHistoricoMinutos;
                padroes.SkipHeadersOnImport = _rascunho.SkipHeadersOnImport;
                Preencher(padroes);
                Informar("Padrões carregados. Salve para aplicar.");
            }
            catch (InvalidOperationException ex)
            {
                Informar(ex.Message, erro: true);
            }
        }

        private void Fechar_Click(object sender, RoutedEventArgs e) => Window.GetWindow(this)?.Close();

        private void Informar(string mensagem, bool erro = false)
        {
            txtStatus.Foreground = erro ? Brushes.DarkRed : Brushes.DarkGreen;
            txtStatus.Text = mensagem;
        }

        private sealed class JornadaEdicao
        {
            public JornadaEdicao(Jornada jornada, bool nova = false)
            {
                Jornada = jornada;
                Nova = nova;
                Duracao = nova ? string.Empty : TimeHelper.FormatarDuracao(jornada.DuracaoMinutos);
            }

            public Jornada Jornada { get; }
            public bool Nova { get; }
            public string Duracao { get; set; }

            public Jornada LerJornada(int linha)
            {
                if (!TimeHelper.TryParseHorario(Duracao, out var duracao) || duracao == TimeSpan.Zero)
                    throw new InvalidOperationException($"Informe a duração da linha {linha} entre 00:01 e 23:59.");

                var jornada = Jornada.CriarCopia();
                jornada.DuracaoMinutos = (int)duracao.TotalMinutes;
                jornada.Nome = jornada.Nome.Trim();
                return jornada;
            }
        }
    }
}

