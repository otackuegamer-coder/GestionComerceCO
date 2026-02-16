using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using GestionComerce;
using GestionComerce.Models;
using GestionComerce.Services;

namespace Superete.Main.Comptabilite.Views
{
    public partial class JournalGeneralView : UserControl
    {
        private User currentUser;
        private ComptabiliteService comptabiliteService;
        private List<EcrituresComptables> ecritures;

        public JournalGeneralView(User u)
        {
            InitializeComponent();
            currentUser = u;
            comptabiliteService = new ComptabiliteService();

            // Set default dates
            DateDebut.SelectedDate = new DateTime(DateTime.Now.Year, 1, 1);
            DateFin.SelectedDate = DateTime.Now;

            LoadJournal();
        }

        private void LoadJournal()
        {
            try
            {
                DateTime? dateDebut = DateDebut.SelectedDate;
                DateTime? dateFin = DateFin.SelectedDate;

                string typeOperation = null;
                if (TypeFilter.SelectedIndex > 0)
                {
                    typeOperation = ((ComboBoxItem)TypeFilter.SelectedItem).Content.ToString();
                }

                ecritures = comptabiliteService.ObtenirJournalGeneral(dateDebut, dateFin, typeOperation);

                JournalDataGrid.ItemsSource = ecritures;

                // Calculate totals
                decimal totalDebit = ecritures.Sum(e => e.Debit);
                decimal totalCredit = ecritures.Sum(e => e.Credit);
                decimal difference = totalDebit - totalCredit;

                TxtTotalDebit.Text = string.Format("{0:N2} DH", totalDebit);
                TxtTotalCredit.Text = string.Format("{0:N2} DH", totalCredit);
                TxtDifference.Text = string.Format("{0:N2} DH", Math.Abs(difference));
                TxtNombreEcritures.Text = string.Format("{0} écritures", ecritures.Count);

                // Color the difference based on balance
                if (Math.Abs(difference) < 0.01m)
                {
                    TxtDifference.Foreground = new System.Windows.Media.SolidColorBrush(
                        (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#10B981"));
                }
                else
                {
                    TxtDifference.Foreground = new System.Windows.Media.SolidColorBrush(
                        (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#EF4444"));
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format("Erreur: {0}", ex.Message), "Erreur",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Filter_Click(object sender, RoutedEventArgs e)
        {
            LoadJournal();
        }

        private void ExportExcel_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("Fonctionnalité d'export Excel en cours de développement", "Info",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}