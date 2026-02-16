using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GestionComerce.Main.Inventory
{
    public partial class WManualArticleSelection : Window
    {
        private List<Article> allArticles;
        private List<Famille> allFamilles;
        private List<Fournisseur> allFournisseurs;
        public List<Article> SelectedArticles { get; private set; }
        private int selectedCategoryId = -1;

        // Dictionary to store custom quantities for each article
        private Dictionary<int, decimal> customQuantities = new Dictionary<int, decimal>();

        public WManualArticleSelection(List<Article> articles, List<Famille> familles, List<Fournisseur> fournisseurs)
        {
            InitializeComponent();
            this.allArticles = articles;
            this.allFamilles = familles;
            this.allFournisseurs = fournisseurs;
            this.SelectedArticles = new List<Article>();

            LoadCategoryFilter();
            LoadArticles();
        }

        private void LoadCategoryFilter()
        {
            CategoryFilterComboBox.Items.Clear();

            ComboBoxItem allItem = new ComboBoxItem
            {
                Content = "📦 Toutes les catégories",
                Tag = -1,
                FontWeight = FontWeights.Bold
            };
            CategoryFilterComboBox.Items.Add(allItem);

            foreach (Famille famille in allFamilles)
            {
                int articleCount = 0;
                foreach (Article a in allArticles)
                {
                    if (a.FamillyID == famille.FamilleID && a.Etat)
                    {
                        articleCount++;
                    }
                }

                if (articleCount > 0)
                {
                    ComboBoxItem item = new ComboBoxItem
                    {
                        Content = $"📁 {famille.FamilleName} ({articleCount})",
                        Tag = famille.FamilleID
                    };
                    CategoryFilterComboBox.Items.Add(item);
                }
            }

            CategoryFilterComboBox.SelectedIndex = 0;
        }

        private void CategoryFilter_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (CategoryFilterComboBox.SelectedItem is ComboBoxItem selectedItem)
            {
                selectedCategoryId = (int)selectedItem.Tag;
                LoadArticles(SearchTextBox?.Text?.Trim() ?? "");
            }
        }

        private void LoadArticles(string searchText = "")
        {
            ArticlesListPanel.Children.Clear();

            int displayedCount = 0;

            foreach (Article article in allArticles)
            {
                if (!article.Etat) continue;

                // Filter by category
                if (selectedCategoryId != -1 && article.FamillyID != selectedCategoryId)
                    continue;

                // Filter by search text
                if (!string.IsNullOrEmpty(searchText))
                {
                    bool matches = false;

                    if (article.ArticleName != null &&
                        article.ArticleName.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0)
                        matches = true;

                    if (article.Code.ToString().Contains(searchText))
                        matches = true;

                    string familleName = GetFamilleName(article.FamillyID);
                    if (!string.IsNullOrEmpty(familleName) &&
                        familleName.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0)
                        matches = true;

                    string supplierName = GetFournisseurName(article.FournisseurID);
                    if (!string.IsNullOrEmpty(supplierName) &&
                        supplierName.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0)
                        matches = true;

                    if (!matches) continue;
                }

                displayedCount++;
                CreateArticleRow(article);
            }

            TotalArticlesText.Text = $"{displayedCount} article{(displayedCount > 1 ? "s" : "")}";
            UpdateSelectedCount();
        }

        private void CreateArticleRow(Article article)
        {
            Border rowBorder = new Border
            {
                Background = Brushes.White,
                BorderBrush = (Brush)FindResource("BorderLight"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(16, 12, 16, 12),
                Margin = new Thickness(0, 0, 0, 4)
            };

            Grid rowGrid = new Grid();
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });

            // CheckBox
            CheckBox cb = new CheckBox
            {
                VerticalAlignment = VerticalAlignment.Center,
                Tag = article.ArticleID,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            cb.Checked += CheckBox_Changed;
            cb.Unchecked += CheckBox_Changed;
            Grid.SetColumn(cb, 0);
            rowGrid.Children.Add(cb);

            // Article Info
            StackPanel infoPanel = new StackPanel
            {
                Margin = new Thickness(8, 0, 0, 0)
            };

            // Main info
            StackPanel mainInfo = new StackPanel
            {
                Orientation = Orientation.Horizontal
            };

            TextBlock nameText = new TextBlock
            {
                Text = article.ArticleName ?? "Sans nom",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("TextPrimary"),
                Margin = new Thickness(0, 0, 12, 0)
            };
            mainInfo.Children.Add(nameText);

            Border codeBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(239, 246, 255)),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(0, 0, 8, 0)
            };
            codeBadge.Child = new TextBlock
            {
                Text = $"Code: {article.Code}",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("PrimaryBlue")
            };
            mainInfo.Children.Add(codeBadge);

            infoPanel.Children.Add(mainInfo);

            // Details
            StackPanel detailsPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 6, 0, 0)
            };

            string familyName = GetFamilleName(article.FamillyID);
            AddDetailBadge(detailsPanel, "📁", familyName);

            string supplierName = GetFournisseurName(article.FournisseurID);
            AddDetailBadge(detailsPanel, "🏢", supplierName);

            AddDetailBadge(detailsPanel, "📦", $"Stock: {article.Quantite}");
            AddDetailBadge(detailsPanel, "💰", $"{article.PrixVente:F2} DH");

            infoPanel.Children.Add(detailsPanel);

            Grid.SetColumn(infoPanel, 1);
            rowGrid.Children.Add(infoPanel);

            // Quantity Panel
            StackPanel quantityPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };

            TextBlock qtyLabel = new TextBlock
            {
                Text = "Quantité pour devis:",
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = (Brush)FindResource("TextSecondary"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            quantityPanel.Children.Add(qtyLabel);

            // In CreateArticleRow method, update this part:
            TextBox quantityTextBox = new TextBox
            {
                Style = (Style)FindResource("QuantityTextBoxStyle"),
                Tag = article.ArticleID,
                Text = article.Quantite.ToString(),
                IsEnabled = false
            };

            // Store reference to quantity textbox
            if (!customQuantities.ContainsKey(article.ArticleID))
            {
                customQuantities[article.ArticleID] = (decimal)article.Quantite; // FIX: Cast to decimal
            }
            quantityTextBox.Text = customQuantities[article.ArticleID].ToString("0");
            quantityTextBox.TextChanged += (s, e) =>
            {
                if (decimal.TryParse(quantityTextBox.Text, out decimal qty))
                {
                    if (qty > article.Quantite)
                    {
                        quantityTextBox.BorderBrush = new SolidColorBrush(Color.FromRgb(239, 68, 68));
                    }
                    else if (qty > 0)
                    {
                        quantityTextBox.BorderBrush = new SolidColorBrush(Color.FromRgb(16, 185, 129));
                        customQuantities[article.ArticleID] = qty;
                    }
                    else
                    {
                        quantityTextBox.BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240));
                    }
                }
                else
                {
                    quantityTextBox.BorderBrush = new SolidColorBrush(Color.FromRgb(239, 68, 68));
                }
            };

            // Enable/disable quantity input based on checkbox
            cb.Checked += (s, e) =>
            {
                quantityTextBox.IsEnabled = true;
                quantityTextBox.Focus();
                quantityTextBox.SelectAll();
            };

            cb.Unchecked += (s, e) =>
            {
                quantityTextBox.IsEnabled = false;
            };

            quantityPanel.Children.Add(quantityTextBox);

            Grid.SetColumn(quantityPanel, 2);
            rowGrid.Children.Add(quantityPanel);

            rowBorder.Child = rowGrid;
            ArticlesListPanel.Children.Add(rowBorder);
        }

        private void AddDetailBadge(StackPanel parent, string icon, string text)
        {
            Border badge = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 8, 0)
            };

            TextBlock textBlock = new TextBlock
            {
                FontSize = 11,
                Foreground = (Brush)FindResource("TextSecondary")
            };
            textBlock.Inlines.Add(new System.Windows.Documents.Run(icon + " "));
            textBlock.Inlines.Add(new System.Windows.Documents.Run(text));

            badge.Child = textBlock;
            parent.Children.Add(badge);
        }

        private string GetFamilleName(int familleId)
        {
            foreach (var famille in allFamilles)
            {
                if (famille.FamilleID == familleId)
                    return famille.FamilleName;
            }
            return "N/A";
        }

        private string GetFournisseurName(int fournisseurId)
        {
            foreach (var fournisseur in allFournisseurs)
            {
                if (fournisseur.FournisseurID == fournisseurId)
                    return fournisseur.Nom;
            }
            return "N/A";
        }

        private void CheckBox_Changed(object sender, RoutedEventArgs e)
        {
            UpdateSelectedCount();
        }

        private void UpdateSelectedCount()
        {
            int count = 0;
            foreach (var child in ArticlesListPanel.Children)
            {
                if (child is Border border && border.Child is Grid grid)
                {
                    foreach (var gridChild in grid.Children)
                    {
                        if (gridChild is CheckBox cb && cb.IsChecked == true)
                        {
                            count++;
                            break;
                        }
                    }
                }
            }
            SelectedCountText.Text = count.ToString();
        }

        private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            LoadArticles(SearchTextBox.Text.Trim());
        }

        private void SelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var child in ArticlesListPanel.Children)
            {
                if (child is Border border && border.Child is Grid grid)
                {
                    foreach (var gridChild in grid.Children)
                    {
                        if (gridChild is CheckBox cb)
                        {
                            cb.IsChecked = true;
                            break;
                        }
                    }
                }
            }
        }

        private void DeselectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var child in ArticlesListPanel.Children)
            {
                if (child is Border border && border.Child is Grid grid)
                {
                    foreach (var gridChild in grid.Children)
                    {
                        if (gridChild is CheckBox cb)
                        {
                            cb.IsChecked = false;
                            break;
                        }
                    }
                }
            }
        }

        private void Validate_Click(object sender, RoutedEventArgs e)
        {
            SelectedArticles.Clear();
            List<string> errors = new List<string>();

            foreach (var child in ArticlesListPanel.Children)
            {
                if (child is Border border && border.Child is Grid grid)
                {
                    CheckBox cb = null;

                    foreach (var gridChild in grid.Children)
                    {
                        if (gridChild is CheckBox checkbox)
                            cb = checkbox;
                        else if (gridChild is StackPanel sp)
                        {
                            foreach (var spChild in sp.Children)
                            {
                                if (spChild is TextBox tb && tb.Tag != null)
                                {
                                    // Found quantity textbox
                                }
                            }
                        }
                    }

                    if (cb != null && cb.IsChecked == true && cb.Tag != null)
                    {
                        int articleId = (int)cb.Tag;

                        Article foundArticle = null;
                        foreach (Article a in allArticles)
                        {
                            if (a.ArticleID == articleId)
                            {
                                foundArticle = a;
                                break;
                            }
                        }

                        if (foundArticle != null)
                        {
                            if (customQuantities.ContainsKey(articleId))
                            {
                                decimal customQty = customQuantities[articleId];

                                if (customQty <= 0)
                                {
                                    errors.Add($"• {foundArticle.ArticleName}: La quantité doit être supérieure à 0");
                                    continue;
                                }

                                if (customQty > foundArticle.Quantite)
                                {
                                    errors.Add($"• {foundArticle.ArticleName}: Quantité demandée ({customQty}) dépasse le stock ({foundArticle.Quantite})");
                                    continue;
                                }

                                Article articleCopy = new Article
                                {
                                    ArticleID = foundArticle.ArticleID,
                                    Code = foundArticle.Code,
                                    ArticleName = foundArticle.ArticleName,
                                    FamillyID = foundArticle.FamillyID,
                                    FournisseurID = foundArticle.FournisseurID,
                                    marque = foundArticle.marque,
                                    numeroLot = foundArticle.numeroLot,
                                    bonlivraison = foundArticle.bonlivraison,
                                    DateExpiration = foundArticle.DateExpiration,
                                    Quantite = (int)customQty,
                                    PrixVente = foundArticle.PrixVente,
                                    tva = foundArticle.tva,
                                    Etat = foundArticle.Etat
                                };

                                SelectedArticles.Add(articleCopy);
                            }
                        }
                    }
                }
            }

            if (errors.Count > 0)
            {
                string errorMessage = "Veuillez corriger les erreurs suivantes:\n\n" + string.Join("\n", errors);
                MessageBox.Show(errorMessage, "Erreurs de validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (SelectedArticles.Count == 0)
            {
                MessageBox.Show("Veuillez sélectionner au moins un article.",
                    "Attention", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // FIX: Set DialogResult before closing
            try
            {
                this.DialogResult = true;
                this.Close();
            }
            catch (InvalidOperationException)
            {
                // If DialogResult fails, just close
                this.Close();
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                this.DialogResult = false;
                this.Close();
            }
            catch (InvalidOperationException)
            {
                this.Close();
            }
        }
    }
}