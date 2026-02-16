using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Superete;

namespace GestionComerce.Main.Inventory
{
    public partial class WDevisPreview : Window
    {
        private List<Article> selectedArticles;
        private List<Famille> allFamilles;
        private List<Fournisseur> allFournisseurs;
        private DevisConfiguration config;
        private Facture companyInfo;
        private const int ARTICLES_PER_PAGE = 15;

        public WDevisPreview(List<Article> articles, List<Famille> familles,
            List<Fournisseur> fournisseurs, DevisConfiguration configuration)
        {
            InitializeComponent();
            this.selectedArticles = articles;
            this.allFamilles = familles;
            this.allFournisseurs = fournisseurs;
            this.config = configuration;

            ArticleCountText.Text = $"({articles.Count} article{(articles.Count > 1 ? "s" : "")})";

            LoadCompanyInfo();
        }

        private async void LoadCompanyInfo()
        {
            try
            {
                Facture f = new Facture();
                companyInfo = await f.GetFactureAsync();
                GenerateDevis();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Erreur lors du chargement des informations: {ex.Message}",
                    "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void GenerateDevis()
        {
            DevisContent.Children.Clear();

            int totalPages = (int)Math.Ceiling((double)selectedArticles.Count / ARTICLES_PER_PAGE);

            for (int pageNum = 1; pageNum <= totalPages; pageNum++)
            {
                if (pageNum > 1)
                {
                    // Page separator
                    Border pageBreak = new Border
                    {
                        Height = 40,
                        Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
                        Margin = new Thickness(-60, 20, -60, 20)
                    };

                    TextBlock pageBreakText = new TextBlock
                    {
                        Text = "• • •",
                        FontSize = 20,
                        Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    pageBreak.Child = pageBreakText;
                    DevisContent.Children.Add(pageBreak);
                }

                StackPanel page = CreatePage(pageNum, totalPages);
                DevisContent.Children.Add(page);
            }
        }

        private StackPanel CreatePage(int pageNum, int totalPages)
        {
            StackPanel page = new StackPanel();

            // Modern Header
            Grid header = CreateModernHeader(pageNum, totalPages);
            page.Children.Add(header);

            // Gradient Separator
            page.Children.Add(CreateGradientSeparator());

            // Client Info (first page only)
            if (pageNum == 1 && config.ShowClientSection &&
                !string.IsNullOrWhiteSpace(config.ClientName))
            {
                Grid clientInfo = CreateModernClientSection();
                page.Children.Add(clientInfo);
                page.Children.Add(new Border { Height = 30 });
            }

            // Modern Articles Table
            Grid articlesTable = CreateModernArticlesTable(pageNum);
            page.Children.Add(articlesTable);

            // Totals (last page only)
            if (pageNum == totalPages)
            {
                page.Children.Add(new Border { Height = 30 });
                Grid totals = CreateModernTotalsSection();
                page.Children.Add(totals);

                if (config.ShowNotes || config.ShowPaymentTerms)
                {
                    page.Children.Add(new Border { Height = 30 });
                    StackPanel footer = CreateModernFooterSection();
                    page.Children.Add(footer);
                }
            }

            // Modern Page Number
            page.Children.Add(CreatePageNumber(pageNum, totalPages));

            return page;
        }

        private Grid CreateModernHeader(int pageNum, int totalPages)
        {
            Grid header = new Grid
            {
                Margin = new Thickness(0, 0, 0, 30)
            };

            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left side - Company
            StackPanel leftPanel = new StackPanel();

            if (config.ShowLogo && !string.IsNullOrWhiteSpace(companyInfo?.LogoPath) &&
                File.Exists(companyInfo.LogoPath))
            {
                try
                {
                    Border logoBorder = new Border
                    {
                        Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
                        CornerRadius = new CornerRadius(8),
                        Padding = new Thickness(12),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Margin = new Thickness(0, 0, 0, 16)
                    };

                    Image logo = new Image
                    {
                        Source = new BitmapImage(new Uri(companyInfo.LogoPath, UriKind.Absolute)),
                        Width = 140,
                        Height = 70,
                        Stretch = Stretch.Uniform
                    };
                    logoBorder.Child = logo;
                    leftPanel.Children.Add(logoBorder);
                }
                catch { }
            }

            if (config.ShowCompanyName && !string.IsNullOrWhiteSpace(companyInfo?.Name))
            {
                TextBlock companyName = new TextBlock
                {
                    Text = companyInfo.Name,
                    FontSize = 20,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
                    Margin = new Thickness(0, 0, 0, 8)
                };
                leftPanel.Children.Add(companyName);
            }

            StackPanel companyDetails = new StackPanel();

            if (config.ShowICE && !string.IsNullOrWhiteSpace(companyInfo?.ICE))
                companyDetails.Children.Add(CreateInfoRow("ICE:", companyInfo.ICE));

            if (config.ShowVAT && !string.IsNullOrWhiteSpace(companyInfo?.VAT))
                companyDetails.Children.Add(CreateInfoRow("TVA:", companyInfo.VAT));

            if (config.ShowCompanyId && !string.IsNullOrWhiteSpace(companyInfo?.CompanyId))
                companyDetails.Children.Add(CreateInfoRow("ID:", companyInfo.CompanyId));

            if (config.ShowTelephone && !string.IsNullOrWhiteSpace(companyInfo?.Telephone))
                companyDetails.Children.Add(CreateInfoRow("Tél:", companyInfo.Telephone));

            if (config.ShowAdresse && !string.IsNullOrWhiteSpace(companyInfo?.Adresse))
                companyDetails.Children.Add(CreateInfoRow("Adresse:", companyInfo.Adresse));

            leftPanel.Children.Add(companyDetails);
            Grid.SetColumn(leftPanel, 0);
            header.Children.Add(leftPanel);

            // Right side - Devis Info (first page only)
            if (pageNum == 1)
            {
                Border devisBorder = new Border
                {
                    Background = new LinearGradientBrush
                    {
                        StartPoint = new Point(0, 0),
                        EndPoint = new Point(1, 1),
                        GradientStops = new GradientStopCollection
                        {
                            new GradientStop(Color.FromRgb(59, 130, 246), 0),
                            new GradientStop(Color.FromRgb(37, 99, 235), 1)
                        }
                    },
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(24),
                    HorizontalAlignment = HorizontalAlignment.Right
                };

                StackPanel devisPanel = new StackPanel();

                TextBlock devisTitle = new TextBlock
                {
                    Text = "DEVIS",
                    FontSize = 32,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    Margin = new Thickness(0, 0, 0, 16)
                };
                devisPanel.Children.Add(devisTitle);

                if (config.ShowDevisNumber)
                {
                    string devisNumber = $"DEV-{DateTime.Now:yyyyMMdd}-{new Random().Next(1000, 9999)}";
                    devisPanel.Children.Add(CreateWhiteInfoRow("N°:", devisNumber));
                }

                if (config.ShowDevisDate)
                {
                    devisPanel.Children.Add(CreateWhiteInfoRow("Date:", DateTime.Now.ToString("dd/MM/yyyy")));
                }

                if (config.ShowValidity)
                {
                    DateTime validUntil = DateTime.Now.AddDays(config.ValidityDays);
                    devisPanel.Children.Add(CreateWhiteInfoRow("Valide jusqu'au:", validUntil.ToString("dd/MM/yyyy")));
                }

                devisBorder.Child = devisPanel;
                Grid.SetColumn(devisBorder, 1);
                header.Children.Add(devisBorder);
            }

            return header;
        }

        private Border CreateGradientSeparator()
        {
            Border separator = new Border
            {
                Height = 3,
                Margin = new Thickness(0, 0, 0, 30)
            };

            separator.Background = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0.5),
                EndPoint = new Point(1, 0.5),
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(0, 59, 130, 246), 0),
                    new GradientStop(Color.FromRgb(59, 130, 246), 0.5),
                    new GradientStop(Color.FromArgb(0, 59, 130, 246), 1)
                }
            };

            return separator;
        }

        private Grid CreateModernClientSection()
        {
            Border clientBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(239, 246, 255)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(191, 219, 254)),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(24)
            };

            StackPanel clientPanel = new StackPanel();

            // Client header
            StackPanel headerPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 16)
            };

            Border iconBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(59, 130, 246)),
                CornerRadius = new CornerRadius(8),
                Width = 40,
                Height = 40,
                Margin = new Thickness(0, 0, 12, 0)
            };

            TextBlock iconText = new TextBlock
            {
                Text = "👤",
                FontSize = 20,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            iconBorder.Child = iconText;
            headerPanel.Children.Add(iconBorder);

            TextBlock clientTitle = new TextBlock
            {
                Text = "INFORMATIONS CLIENT",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(59, 130, 246)),
                VerticalAlignment = VerticalAlignment.Center
            };
            headerPanel.Children.Add(clientTitle);

            clientPanel.Children.Add(headerPanel);

            if (!string.IsNullOrWhiteSpace(config.ClientName))
                clientPanel.Children.Add(CreateClientInfoRow("Nom:", config.ClientName, true));

            if (!string.IsNullOrWhiteSpace(config.ClientICE))
                clientPanel.Children.Add(CreateClientInfoRow("ICE:", config.ClientICE));

            if (!string.IsNullOrWhiteSpace(config.ClientAddress))
                clientPanel.Children.Add(CreateClientInfoRow("Adresse:", config.ClientAddress));

            clientBorder.Child = clientPanel;

            Grid container = new Grid();
            container.Children.Add(clientBorder);
            return container;
        }

        private Grid CreateModernArticlesTable(int pageNum)
        {
            int startIdx = (pageNum - 1) * ARTICLES_PER_PAGE;
            int endIdx = Math.Min(startIdx + ARTICLES_PER_PAGE, selectedArticles.Count);

            StackPanel tableContainer = new StackPanel();

            // Table Header
            Border headerBorder = new Border
            {
                Background = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(1, 0),
                    GradientStops = new GradientStopCollection
            {
                new GradientStop(Color.FromRgb(30, 41, 59), 0),
                new GradientStop(Color.FromRgb(51, 65, 85), 1)
            }
                },
                CornerRadius = new CornerRadius(10, 10, 0, 0),
                Padding = new Thickness(16, 14, 16, 14)
            };

            Grid headerGrid = new Grid();

            List<string> headers = new List<string>();
            List<double> widths = new List<double>();

            if (config.ShowCode) { headers.Add("CODE"); widths.Add(80); }
            if (config.ShowArticleName) { headers.Add("ARTICLE"); widths.Add(200); }
            if (config.ShowFamille) { headers.Add("FAMILLE"); widths.Add(120); }
            if (config.ShowQuantity) { headers.Add("QTÉ"); widths.Add(60); }
            if (config.ShowUnitPrice) { headers.Add("P.U. HT"); widths.Add(80); }
            if (config.ShowTVA) { headers.Add("TVA"); widths.Add(50); }
            if (config.ShowTotalPrice) { headers.Add("TOTAL HT"); widths.Add(100); }

            // FIX: Create column definitions based on actual header count
            for (int i = 0; i < headers.Count; i++)
            {
                if (i == 1 && config.ShowArticleName) // Article name column should be star
                {
                    headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                }
                else
                {
                    headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(widths[i]) });
                }
            }

            for (int i = 0; i < headers.Count; i++)
            {
                TextBlock headerText = new TextBlock
                {
                    Text = headers[i],
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    Padding = new Thickness(8, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(headerText, i);
                headerGrid.Children.Add(headerText);
            }

            headerBorder.Child = headerGrid;
            tableContainer.Children.Add(headerBorder);

            // Table Rows
            for (int idx = startIdx; idx < endIdx; idx++)
            {
                Article article = selectedArticles[idx];
                bool isEven = (idx - startIdx) % 2 == 0;

                Border rowBorder = new Border
                {
                    Background = isEven ?
                        Brushes.White :
                        new SolidColorBrush(Color.FromRgb(248, 250, 252)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Padding = new Thickness(16, 12, 16, 12)
                };

                Grid rowGrid = new Grid();

                // FIX: Create same column structure as header
                for (int i = 0; i < headers.Count; i++)
                {
                    if (i == 1 && config.ShowArticleName)
                    {
                        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    }
                    else
                    {
                        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(widths[i]) });
                    }
                }

                int colIdx = 0;
                if (config.ShowCode)
                {
                    AddModernCell(rowGrid, article.Code.ToString(), colIdx++, false);
                }
                if (config.ShowArticleName)
                {
                    AddModernCell(rowGrid, article.ArticleName ?? "", colIdx++, true);
                }
                if (config.ShowFamille)
                {
                    AddModernCell(rowGrid, GetFamilleName(article.FamillyID), colIdx++, false);
                }
                if (config.ShowQuantity)
                {
                    AddModernCell(rowGrid, article.Quantite.ToString(), colIdx++, false, true);
                }
                if (config.ShowUnitPrice)
                {
                    AddModernCell(rowGrid, $"{article.PrixVente:F2}", colIdx++, false, false, "DH");
                }
                if (config.ShowTVA)
                {
                    AddModernCell(rowGrid, $"{article.tva}%", colIdx++, false, true);
                }
                if (config.ShowTotalPrice)
                {
                    decimal total = article.PrixVente * article.Quantite;
                    AddModernCell(rowGrid, $"{total:F2}", colIdx++, false, false, "DH", true);
                }

                rowBorder.Child = rowGrid;
                tableContainer.Children.Add(rowBorder);
            }

            // Bottom border
            Border bottomBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                Height = 2,
                CornerRadius = new CornerRadius(0, 0, 10, 10)
            };
            tableContainer.Children.Add(bottomBorder);

            Grid container = new Grid();
            container.Children.Add(tableContainer);
            return container;
        }

        private void AddModernCell(Grid grid, string text, int column, bool isName = false, bool isCenter = false, string suffix = "", bool isBold = false)
        {
            TextBlock cellText = new TextBlock
            {
                Text = text + (string.IsNullOrEmpty(suffix) ? "" : " " + suffix),
                FontSize = isName ? 11 : 10,
                FontWeight = isBold ? FontWeights.Bold : (isName ? FontWeights.SemiBold : FontWeights.Normal),
                Foreground = isBold ? new SolidColorBrush(Color.FromRgb(59, 130, 246)) : new SolidColorBrush(Color.FromRgb(51, 65, 85)),
                Padding = new Thickness(8, 0, 8, 0),
                TextWrapping = isName ? TextWrapping.Wrap : TextWrapping.NoWrap,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = isCenter ? TextAlignment.Center : TextAlignment.Left
            };
            Grid.SetColumn(cellText, column);
            grid.Children.Add(cellText);
        }

        private Grid CreateModernTotalsSection()
        {
            Border totalsBorder = new Border
            {
                Background = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(1, 1),
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromRgb(239, 246, 255), 0),
                        new GradientStop(Color.FromRgb(219, 234, 254), 1)
                    }
                },
                BorderBrush = new SolidColorBrush(Color.FromRgb(147, 197, 253)),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(24),
                HorizontalAlignment = HorizontalAlignment.Right,
                MinWidth = 350
            };

            StackPanel totalsPanel = new StackPanel();

            // Calculate totals
            decimal subtotal = 0;
            decimal totalTVA = 0;

            foreach (Article article in selectedArticles)
            {
                decimal articleTotal = article.PrixVente * article.Quantite;
                subtotal += articleTotal;
                totalTVA += (articleTotal * article.tva / 100);
            }

            decimal grandTotal = subtotal + totalTVA;

            if (config.ShowSubtotal)
            {
                totalsPanel.Children.Add(CreateTotalRow("Sous-total HT:", $"{subtotal:F2} DH", false));
            }

            if (config.ShowTVATotal)
            {
                totalsPanel.Children.Add(CreateTotalRow("Total TVA:", $"{totalTVA:F2} DH", false));
            }

            // Separator before grand total
            Border separator = new Border
            {
                Height = 1,
                Background = new SolidColorBrush(Color.FromRgb(147, 197, 253)),
                Margin = new Thickness(0, 12, 0, 12)
            };
            totalsPanel.Children.Add(separator);

            if (config.ShowGrandTotal)
            {
                totalsPanel.Children.Add(CreateTotalRow("TOTAL TTC:", $"{grandTotal:F2} DH", true));
            }

            totalsBorder.Child = totalsPanel;

            Grid container = new Grid();
            container.Children.Add(totalsBorder);
            return container;
        }

        private Grid CreateTotalRow(string label, string value, bool isGrandTotal)
        {
            Grid row = new Grid
            {
                Margin = new Thickness(0, 4, 0, 4)
            };

            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock labelText = new TextBlock
            {
                Text = label,
                FontSize = isGrandTotal ? 16 : 13,
                FontWeight = isGrandTotal ? FontWeights.Bold : FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59))
            };
            Grid.SetColumn(labelText, 0);
            row.Children.Add(labelText);

            TextBlock valueText = new TextBlock
            {
                Text = value,
                FontSize = isGrandTotal ? 18 : 13,
                FontWeight = FontWeights.Bold,
                Foreground = isGrandTotal ?
                    new SolidColorBrush(Color.FromRgb(59, 130, 246)) :
                    new SolidColorBrush(Color.FromRgb(51, 65, 85))
            };
            Grid.SetColumn(valueText, 1);
            row.Children.Add(valueText);

            return row;
        }

        private StackPanel CreateModernFooterSection()
        {
            StackPanel footer = new StackPanel();

            if (config.ShowPaymentTerms && !string.IsNullOrWhiteSpace(config.PaymentTerms))
            {
                footer.Children.Add(CreateFooterBox("💳 Conditions de paiement", config.PaymentTerms, "#FEF3C7", "#F59E0B"));
            }

            if (config.ShowNotes && !string.IsNullOrWhiteSpace(config.Notes))
            {
                if (footer.Children.Count > 0)
                    footer.Children.Add(new Border { Height = 16 });

                footer.Children.Add(CreateFooterBox("📝 Notes / Remarques", config.Notes, "#FEE2E2", "#EF4444"));
            }

            return footer;
        }

        private Border CreateFooterBox(string title, string content, string bgColor, string accentColor)
        {
            Border box = new Border
            {
                Background = (Brush)new BrushConverter().ConvertFrom(bgColor),
                BorderBrush = (Brush)new BrushConverter().ConvertFrom(accentColor),
                BorderThickness = new Thickness(2, 2, 2, 2),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(20)
            };

            StackPanel panel = new StackPanel();

            TextBlock titleBlock = new TextBlock
            {
                Text = title,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = (Brush)new BrushConverter().ConvertFrom(accentColor),
                Margin = new Thickness(0, 0, 0, 8)
            };
            panel.Children.Add(titleBlock);

            TextBlock contentBlock = new TextBlock
            {
                Text = content,
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 18
            };
            panel.Children.Add(contentBlock);

            box.Child = panel;
            return box;
        }

        private Border CreatePageNumber(int pageNum, int totalPages)
        {
            Border pageNumBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
                CornerRadius = new CornerRadius(20),
                Padding = new Thickness(16, 8, 16, 8),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 30, 0, 0)
            };

            TextBlock pageNumText = new TextBlock
            {
                Text = $"Page {pageNum} / {totalPages}",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139))
            };
            pageNumBorder.Child = pageNumText;

            return pageNumBorder;
        }

        private StackPanel CreateInfoRow(string label, string value)
        {
            StackPanel row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 2, 0, 2)
            };

            TextBlock labelBlock = new TextBlock
            {
                Text = label,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                Width = 80
            };
            row.Children.Add(labelBlock);

            TextBlock valueBlock = new TextBlock
            {
                Text = value,
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(51, 65, 85))
            };
            row.Children.Add(valueBlock);

            return row;
        }

        private StackPanel CreateWhiteInfoRow(string label, string value)
        {
            StackPanel row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 4, 0, 4)
            };

            TextBlock labelBlock = new TextBlock
            {
                Text = label,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)),
                Width = 120
            };
            row.Children.Add(labelBlock);

            TextBlock valueBlock = new TextBlock
            {
                Text = value,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White
            };
            row.Children.Add(valueBlock);

            return row;
        }

        private StackPanel CreateClientInfoRow(string label, string value, bool isBold = false)
        {
            StackPanel row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 4, 0, 4)
            };

            TextBlock labelBlock = new TextBlock
            {
                Text = label,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                Width = 100
            };
            row.Children.Add(labelBlock);

            TextBlock valueBlock = new TextBlock
            {
                Text = value,
                FontSize = 12,
                FontWeight = isBold ? FontWeights.Bold : FontWeights.Normal,
                Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59))
            };
            row.Children.Add(valueBlock);

            return row;
        }

        private string GetFamilleName(int familleId)
        {
            foreach (var famille in allFamilles)
            {
                if (famille.FamilleID == familleId)
                    return famille.FamilleName;
            }
            return "";
        }

        private string GetFournisseurName(int fournisseurId)
        {
            foreach (var fournisseur in allFournisseurs)
            {
                if (fournisseur.FournisseurID == fournisseurId)
                    return fournisseur.Nom;
            }
            return "";
        }

        private void Print_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                PrintDialog printDialog = new PrintDialog();
                if (printDialog.ShowDialog() == true)
                {
                    printDialog.PrintVisual(PrintArea, "Devis");
                    MessageBox.Show("Impression lancée avec succès!", "Succès",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Erreur lors de l'impression: {ex.Message}",
                    "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SavePDF_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("La fonctionnalité d'export PDF nécessite une bibliothèque externe comme iTextSharp ou PdfSharp.\n\nVous pouvez utiliser 'Imprimer' et choisir 'Microsoft Print to PDF' comme imprimante.",
                "Information", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}