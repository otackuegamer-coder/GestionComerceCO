using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using GestionComerce.Models;

namespace GestionComerce.Services
{
    public class ComptabiliteService
    {
        // =============================================
        // AUTOMATIC JOURNAL ENTRY GENERATION
        // =============================================

        /// <summary>
        /// Generates journal entry for a Sale (Operation)
        /// </summary>
        public int EnregistrerVente(int operationID, decimal totalAmount, int? paymentMethodID, int? clientID, DateTime? dateOperation)
        {
            try
            {
                using (SqlConnection conn = DBHelper.GetConnection())
                {
                    conn.Open();
                    SqlTransaction transaction = conn.BeginTransaction();

                    try
                    {
                        // Get client name if exists
                        string clientName = "Comptant";
                        if (clientID.HasValue && clientID.Value > 0)
                        {
                            string clientQuery = "SELECT ISNULL(NomComplet, Nom) FROM Clients WHERE ClientID = @ClientID";
                            using (SqlCommand cmd = new SqlCommand(clientQuery, conn, transaction))
                            {
                                cmd.Parameters.AddWithValue("@ClientID", clientID.Value);
                                object result = cmd.ExecuteScalar();
                                if (result != null)
                                    clientName = result.ToString();
                            }
                        }

                        // Determine treasury account
                        string compteTresorerie = DeterminerCompteTresorerie(paymentMethodID);
                        string numPiece = string.Format("VE-{0:yyyyMMdd}-{1}", DateTime.Now, operationID);
                        DateTime dateEcriture = dateOperation ?? DateTime.Now;

                        // Create journal entry
                        string insertJournal = @"
                            INSERT INTO JournalComptable (NumPiece, DateEcriture, Libelle, TypeOperation, RefExterne, EstValide, DateCreation)
                            VALUES (@NumPiece, @DateEcriture, @Libelle, @TypeOperation, @RefExterne, 0, GETDATE());
                            SELECT CAST(SCOPE_IDENTITY() AS INT);";

                        int journalID;
                        using (SqlCommand cmd = new SqlCommand(insertJournal, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@NumPiece", numPiece);
                            cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                            cmd.Parameters.AddWithValue("@Libelle", string.Format("Vente N° {0} - Client: {1}", operationID, clientName));
                            cmd.Parameters.AddWithValue("@TypeOperation", "Vente");
                            cmd.Parameters.AddWithValue("@RefExterne", string.Format("OP-{0}", operationID));
                            journalID = (int)cmd.ExecuteScalar();
                        }

                        // Calculate amounts
                        decimal montantHT = totalAmount / 1.20m;
                        decimal montantTVA = totalAmount - montantHT;

                        // Insert accounting lines
                        string insertEcriture = @"
                            INSERT INTO EcrituresComptables (JournalID, CodeCompte, Libelle, Debit, Credit, DateEcriture)
                            VALUES (@JournalID, @CodeCompte, @Libelle, @Debit, @Credit, @DateEcriture)";

                        // Debit: Treasury
                        using (SqlCommand cmd = new SqlCommand(insertEcriture, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@JournalID", journalID);
                            cmd.Parameters.AddWithValue("@CodeCompte", compteTresorerie);
                            cmd.Parameters.AddWithValue("@Libelle", string.Format("Encaissement vente N° {0}", operationID));
                            cmd.Parameters.AddWithValue("@Debit", totalAmount);
                            cmd.Parameters.AddWithValue("@Credit", 0);
                            cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                            cmd.ExecuteNonQuery();
                        }

                        // Credit: Sales Revenue
                        using (SqlCommand cmd = new SqlCommand(insertEcriture, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@JournalID", journalID);
                            cmd.Parameters.AddWithValue("@CodeCompte", "7111");
                            cmd.Parameters.AddWithValue("@Libelle", string.Format("Vente marchandises N° {0}", operationID));
                            cmd.Parameters.AddWithValue("@Debit", 0);
                            cmd.Parameters.AddWithValue("@Credit", montantHT);
                            cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                            cmd.ExecuteNonQuery();
                        }

                        // Credit: TVA
                        using (SqlCommand cmd = new SqlCommand(insertEcriture, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@JournalID", journalID);
                            cmd.Parameters.AddWithValue("@CodeCompte", "4455");
                            cmd.Parameters.AddWithValue("@Libelle", string.Format("TVA facturée N° {0}", operationID));
                            cmd.Parameters.AddWithValue("@Debit", 0);
                            cmd.Parameters.AddWithValue("@Credit", montantTVA);
                            cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                            cmd.ExecuteNonQuery();
                        }

                        transaction.Commit();
                        return journalID;
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception(string.Format("Erreur lors de l'enregistrement comptable de la vente: {0}", ex.Message), ex);
            }
        }

        /// <summary>
        /// Generates journal entry for Purchase
        /// </summary>
        public int EnregistrerAchat(int factureID, decimal totalAmount, string numeroFacture, int? fournisseurID, DateTime? dateFacture)
        {
            try
            {
                using (SqlConnection conn = DBHelper.GetConnection())
                {
                    conn.Open();
                    SqlTransaction transaction = conn.BeginTransaction();

                    try
                    {
                        // Get supplier name
                        string fournisseurName = "Fournisseur";
                        if (fournisseurID.HasValue && fournisseurID.Value > 0)
                        {
                            string supplierQuery = "SELECT ISNULL(NomComplet, Nom) FROM Fournisseurs WHERE FournisseurID = @FournisseurID";
                            using (SqlCommand cmd = new SqlCommand(supplierQuery, conn, transaction))
                            {
                                cmd.Parameters.AddWithValue("@FournisseurID", fournisseurID.Value);
                                object result = cmd.ExecuteScalar();
                                if (result != null)
                                    fournisseurName = result.ToString();
                            }
                        }

                        string numPiece = string.Format("AC-{0:yyyyMMdd}-{1}", DateTime.Now, factureID);
                        DateTime dateEcriture = dateFacture ?? DateTime.Now;

                        // Create journal
                        string insertJournal = @"
                            INSERT INTO JournalComptable (NumPiece, DateEcriture, Libelle, TypeOperation, RefExterne, EstValide, DateCreation)
                            VALUES (@NumPiece, @DateEcriture, @Libelle, @TypeOperation, @RefExterne, 0, GETDATE());
                            SELECT CAST(SCOPE_IDENTITY() AS INT);";

                        int journalID;
                        using (SqlCommand cmd = new SqlCommand(insertJournal, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@NumPiece", numPiece);
                            cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                            cmd.Parameters.AddWithValue("@Libelle", string.Format("Achat N° {0} - {1}", numeroFacture, fournisseurName));
                            cmd.Parameters.AddWithValue("@TypeOperation", "Achat");
                            cmd.Parameters.AddWithValue("@RefExterne", string.Format("FA-{0}", factureID));
                            journalID = (int)cmd.ExecuteScalar();
                        }

                        decimal montantHT = totalAmount / 1.20m;
                        decimal montantTVA = totalAmount - montantHT;

                        string insertEcriture = @"
                            INSERT INTO EcrituresComptables (JournalID, CodeCompte, Libelle, Debit, Credit, DateEcriture)
                            VALUES (@JournalID, @CodeCompte, @Libelle, @Debit, @Credit, @DateEcriture)";

                        // Debit: Purchases
                        using (SqlCommand cmd = new SqlCommand(insertEcriture, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@JournalID", journalID);
                            cmd.Parameters.AddWithValue("@CodeCompte", "6111");
                            cmd.Parameters.AddWithValue("@Libelle", string.Format("Achat marchandises {0}", numeroFacture));
                            cmd.Parameters.AddWithValue("@Debit", montantHT);
                            cmd.Parameters.AddWithValue("@Credit", 0);
                            cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                            cmd.ExecuteNonQuery();
                        }

                        // Debit: TVA Recoverable
                        using (SqlCommand cmd = new SqlCommand(insertEcriture, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@JournalID", journalID);
                            cmd.Parameters.AddWithValue("@CodeCompte", "3455");
                            cmd.Parameters.AddWithValue("@Libelle", string.Format("TVA récupérable {0}", numeroFacture));
                            cmd.Parameters.AddWithValue("@Debit", montantTVA);
                            cmd.Parameters.AddWithValue("@Credit", 0);
                            cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                            cmd.ExecuteNonQuery();
                        }

                        // Credit: Supplier
                        using (SqlCommand cmd = new SqlCommand(insertEcriture, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@JournalID", journalID);
                            cmd.Parameters.AddWithValue("@CodeCompte", "4411");
                            cmd.Parameters.AddWithValue("@Libelle", string.Format("Dette {0}", fournisseurName));
                            cmd.Parameters.AddWithValue("@Debit", 0);
                            cmd.Parameters.AddWithValue("@Credit", totalAmount);
                            cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                            cmd.ExecuteNonQuery();
                        }

                        transaction.Commit();
                        return journalID;
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception(string.Format("Erreur achat: {0}", ex.Message), ex);
            }
        }

        /// <summary>
        /// Generates journal entry for Salary
        /// </summary>
        public int EnregistrerSalaire(int salaireID, int? employeID, decimal salaireBrut, decimal cotisationCNSS,
            decimal cotisationPatronaleCNSS, decimal cotisationAMO, decimal montantIR, decimal salaireNet, DateTime? datePaiement, DateTime mois)
        {
            try
            {
                using (SqlConnection conn = DBHelper.GetConnection())
                {
                    conn.Open();
                    SqlTransaction transaction = conn.BeginTransaction();

                    try
                    {
                        // Get employee name
                        string employeName = "Employé";
                        if (employeID.HasValue && employeID.Value > 0)
                        {
                            string empQuery = "SELECT ISNULL(NomComplet, Nom) FROM Employes WHERE EmployeID = @EmployeID";
                            using (SqlCommand cmd = new SqlCommand(empQuery, conn, transaction))
                            {
                                cmd.Parameters.AddWithValue("@EmployeID", employeID.Value);
                                object result = cmd.ExecuteScalar();
                                if (result != null)
                                    employeName = result.ToString();
                            }
                        }

                        string numPiece = string.Format("SA-{0:yyyyMMdd}-{1}", DateTime.Now, salaireID);
                        DateTime dateEcriture = datePaiement ?? DateTime.Now;

                        // Create journal
                        string insertJournal = @"
                            INSERT INTO JournalComptable (NumPiece, DateEcriture, Libelle, TypeOperation, RefExterne, EstValide, DateCreation)
                            VALUES (@NumPiece, @DateEcriture, @Libelle, @TypeOperation, @RefExterne, 0, GETDATE());
                            SELECT CAST(SCOPE_IDENTITY() AS INT);";

                        int journalID;
                        using (SqlCommand cmd = new SqlCommand(insertJournal, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@NumPiece", numPiece);
                            cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                            cmd.Parameters.AddWithValue("@Libelle", string.Format("Salaire {0} - {1:MMMM yyyy}", employeName, mois));
                            cmd.Parameters.AddWithValue("@TypeOperation", "Salaire");
                            cmd.Parameters.AddWithValue("@RefExterne", string.Format("SAL-{0}", salaireID));
                            journalID = (int)cmd.ExecuteScalar();
                        }

                        string insertEcriture = @"
                            INSERT INTO EcrituresComptables (JournalID, CodeCompte, Libelle, Debit, Credit, DateEcriture)
                            VALUES (@JournalID, @CodeCompte, @Libelle, @Debit, @Credit, @DateEcriture)";

                        // Debit: Staff Remuneration
                        using (SqlCommand cmd = new SqlCommand(insertEcriture, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@JournalID", journalID);
                            cmd.Parameters.AddWithValue("@CodeCompte", "6171");
                            cmd.Parameters.AddWithValue("@Libelle", string.Format("Salaire brut {0}", employeName));
                            cmd.Parameters.AddWithValue("@Debit", salaireBrut);
                            cmd.Parameters.AddWithValue("@Credit", 0);
                            cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                            cmd.ExecuteNonQuery();
                        }

                        // Debit: Employer CNSS
                        using (SqlCommand cmd = new SqlCommand(insertEcriture, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@JournalID", journalID);
                            cmd.Parameters.AddWithValue("@CodeCompte", "6181");
                            cmd.Parameters.AddWithValue("@Libelle", string.Format("Cotisation patronale {0}", employeName));
                            cmd.Parameters.AddWithValue("@Debit", cotisationPatronaleCNSS);
                            cmd.Parameters.AddWithValue("@Credit", 0);
                            cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                            cmd.ExecuteNonQuery();
                        }

                        // Credit: CNSS
                        decimal totalCNSS = cotisationCNSS + cotisationPatronaleCNSS;
                        using (SqlCommand cmd = new SqlCommand(insertEcriture, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@JournalID", journalID);
                            cmd.Parameters.AddWithValue("@CodeCompte", "4441");
                            cmd.Parameters.AddWithValue("@Libelle", string.Format("CNSS à payer {0}", employeName));
                            cmd.Parameters.AddWithValue("@Debit", 0);
                            cmd.Parameters.AddWithValue("@Credit", totalCNSS);
                            cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                            cmd.ExecuteNonQuery();
                        }

                        // Credit: AMO
                        if (cotisationAMO > 0)
                        {
                            using (SqlCommand cmd = new SqlCommand(insertEcriture, conn, transaction))
                            {
                                cmd.Parameters.AddWithValue("@JournalID", journalID);
                                cmd.Parameters.AddWithValue("@CodeCompte", "4445");
                                cmd.Parameters.AddWithValue("@Libelle", string.Format("AMO {0}", employeName));
                                cmd.Parameters.AddWithValue("@Debit", 0);
                                cmd.Parameters.AddWithValue("@Credit", cotisationAMO);
                                cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                                cmd.ExecuteNonQuery();
                            }
                        }

                        // Credit: IR
                        if (montantIR > 0)
                        {
                            using (SqlCommand cmd = new SqlCommand(insertEcriture, conn, transaction))
                            {
                                cmd.Parameters.AddWithValue("@JournalID", journalID);
                                cmd.Parameters.AddWithValue("@CodeCompte", "4452");
                                cmd.Parameters.AddWithValue("@Libelle", string.Format("IR {0}", employeName));
                                cmd.Parameters.AddWithValue("@Debit", 0);
                                cmd.Parameters.AddWithValue("@Credit", montantIR);
                                cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                                cmd.ExecuteNonQuery();
                            }
                        }

                        // Credit: Net Salary
                        using (SqlCommand cmd = new SqlCommand(insertEcriture, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@JournalID", journalID);
                            cmd.Parameters.AddWithValue("@CodeCompte", "5121");
                            cmd.Parameters.AddWithValue("@Libelle", string.Format("Salaire net payé {0}", employeName));
                            cmd.Parameters.AddWithValue("@Debit", 0);
                            cmd.Parameters.AddWithValue("@Credit", salaireNet);
                            cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                            cmd.ExecuteNonQuery();
                        }

                        transaction.Commit();
                        return journalID;
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception(string.Format("Erreur salaire: {0}", ex.Message), ex);
            }
        }

        /// <summary>
        /// Generates journal entry for Expense
        /// </summary>
        public int EnregistrerDepense(int expenseID, decimal amount, string category, string beneficiaire, DateTime? dateExpense)
        {
            try
            {
                using (SqlConnection conn = DBHelper.GetConnection())
                {
                    conn.Open();
                    SqlTransaction transaction = conn.BeginTransaction();

                    try
                    {
                        string compteCharge = MapperCategorieDepenseAuCompte(category);
                        string numPiece = string.Format("DP-{0:yyyyMMdd}-{1}", DateTime.Now, expenseID);
                        DateTime dateEcriture = dateExpense ?? DateTime.Now;

                        // Create journal
                        string insertJournal = @"
                            INSERT INTO JournalComptable (NumPiece, DateEcriture, Libelle, TypeOperation, RefExterne, EstValide, DateCreation)
                            VALUES (@NumPiece, @DateEcriture, @Libelle, @TypeOperation, @RefExterne, 0, GETDATE());
                            SELECT CAST(SCOPE_IDENTITY() AS INT);";

                        int journalID;
                        using (SqlCommand cmd = new SqlCommand(insertJournal, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@NumPiece", numPiece);
                            cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                            cmd.Parameters.AddWithValue("@Libelle", string.Format("Dépense: {0} - {1}", beneficiaire ?? category, category));
                            cmd.Parameters.AddWithValue("@TypeOperation", "Depense");
                            cmd.Parameters.AddWithValue("@RefExterne", string.Format("EX-{0}", expenseID));
                            journalID = (int)cmd.ExecuteScalar();
                        }

                        string insertEcriture = @"
                            INSERT INTO EcrituresComptables (JournalID, CodeCompte, Libelle, Debit, Credit, DateEcriture)
                            VALUES (@JournalID, @CodeCompte, @Libelle, @Debit, @Credit, @DateEcriture)";

                        // Debit: Expense
                        using (SqlCommand cmd = new SqlCommand(insertEcriture, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@JournalID", journalID);
                            cmd.Parameters.AddWithValue("@CodeCompte", compteCharge);
                            cmd.Parameters.AddWithValue("@Libelle", beneficiaire ?? category);
                            cmd.Parameters.AddWithValue("@Debit", amount);
                            cmd.Parameters.AddWithValue("@Credit", 0);
                            cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                            cmd.ExecuteNonQuery();
                        }

                        // Credit: Cash
                        using (SqlCommand cmd = new SqlCommand(insertEcriture, conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@JournalID", journalID);
                            cmd.Parameters.AddWithValue("@CodeCompte", "5161");
                            cmd.Parameters.AddWithValue("@Libelle", string.Format("Paiement {0}", category));
                            cmd.Parameters.AddWithValue("@Debit", 0);
                            cmd.Parameters.AddWithValue("@Credit", amount);
                            cmd.Parameters.AddWithValue("@DateEcriture", dateEcriture);
                            cmd.ExecuteNonQuery();
                        }

                        transaction.Commit();
                        return journalID;
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception(string.Format("Erreur dépense: {0}", ex.Message), ex);
            }
        }

        // =============================================
        // FINANCIAL REPORTS
        // =============================================

        public DashboardFinancierDTO GenererDashboardFinancier(DateTime? dateDebut = null, DateTime? dateFin = null)
        {
            try
            {
                if (!dateDebut.HasValue)
                    dateDebut = new DateTime(DateTime.Now.Year, 1, 1);
                if (!dateFin.HasValue)
                    dateFin = DateTime.Now;

                var dashboard = new DashboardFinancierDTO();

                using (SqlConnection conn = DBHelper.GetConnection())
                {
                    conn.Open();

                    dashboard.TotalVentes = ObtenirSoldeCompte("7111", dateDebut, dateFin, conn);
                    dashboard.TotalAchats = ObtenirSoldeCompte("6111", dateDebut, dateFin, conn);
                    dashboard.TotalSalaires = ObtenirSoldeCompte("6171", dateDebut, dateFin, conn);

                    decimal totalCharges = ObtenirSoldeClasse(6, dateDebut, dateFin, conn);
                    dashboard.TotalDepenses = totalCharges - dashboard.TotalAchats - dashboard.TotalSalaires;

                    dashboard.BeneficeNet = dashboard.TotalVentes - (dashboard.TotalAchats + dashboard.TotalSalaires + dashboard.TotalDepenses);

                    dashboard.TresorerieCaisse = ObtenirSoldeCompte("5161", dateDebut, dateFin, conn);
                    dashboard.TresorerieBanque = ObtenirSoldeCompte("5121", dateDebut, dateFin, conn);
                    dashboard.TresorerieTotale = dashboard.TresorerieCaisse + dashboard.TresorerieBanque;
                }

                return dashboard;
            }
            catch (Exception ex)
            {
                throw new Exception(string.Format("Erreur dashboard: {0}", ex.Message), ex);
            }
        }

        public List<EcrituresComptables> ObtenirJournalGeneral(DateTime? dateDebut = null, DateTime? dateFin = null, string typeOperation = null)
        {
            try
            {
                List<EcrituresComptables> ecritures = new List<EcrituresComptables>();

                using (SqlConnection conn = DBHelper.GetConnection())
                {
                    conn.Open();

                    string query = @"
                        SELECT 
                            ec.EcritureID, ec.JournalID, ec.CodeCompte, ec.Libelle, 
                            ec.Debit, ec.Credit, ec.DateEcriture,
                            pc.Libelle as LibelleCompte,
                            j.NumPiece, j.TypeOperation, j.EstValide
                        FROM EcrituresComptables ec
                        INNER JOIN JournalComptable j ON ec.JournalID = j.JournalID
                        INNER JOIN PlanComptable pc ON ec.CodeCompte = pc.CodeCompte
                        WHERE 1=1";

                    if (dateDebut.HasValue)
                        query += " AND j.DateEcriture >= @DateDebut";
                    if (dateFin.HasValue)
                        query += " AND j.DateEcriture <= @DateFin";
                    if (!string.IsNullOrEmpty(typeOperation))
                        query += " AND j.TypeOperation = @TypeOperation";

                    query += " ORDER BY j.DateEcriture DESC, ec.EcritureID";

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        if (dateDebut.HasValue)
                            cmd.Parameters.AddWithValue("@DateDebut", dateDebut.Value);
                        if (dateFin.HasValue)
                            cmd.Parameters.AddWithValue("@DateFin", dateFin.Value);
                        if (!string.IsNullOrEmpty(typeOperation))
                            cmd.Parameters.AddWithValue("@TypeOperation", typeOperation);

                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                ecritures.Add(new EcrituresComptables
                                {
                                    EcritureID = reader.GetInt32(0),
                                    JournalID = reader.GetInt32(1),
                                    CodeCompte = reader.GetString(2),
                                    Libelle = reader.GetString(3),
                                    Debit = reader.GetDecimal(4),
                                    Credit = reader.GetDecimal(5),
                                    DateEcriture = reader.GetDateTime(6),
                                    LibelleCompte = reader.GetString(7)
                                });
                            }
                        }
                    }
                }

                return ecritures;
            }
            catch (Exception ex)
            {
                throw new Exception(string.Format("Erreur journal: {0}", ex.Message), ex);
            }
        }

        public bool ValiderJournal(int journalID, string validePar)
        {
            try
            {
                using (SqlConnection conn = DBHelper.GetConnection())
                {
                    conn.Open();

                    // Verify balance
                    string balanceQuery = @"
                        SELECT SUM(Debit) - SUM(Credit) as Difference
                        FROM EcrituresComptables
                        WHERE JournalID = @JournalID";

                    using (SqlCommand cmd = new SqlCommand(balanceQuery, conn))
                    {
                        cmd.Parameters.AddWithValue("@JournalID", journalID);
                        object result = cmd.ExecuteScalar();
                        if (result != null && result != DBNull.Value)
                        {
                            decimal difference = Convert.ToDecimal(result);
                            if (Math.Abs(difference) > 0.01m)
                                throw new Exception(string.Format("Écriture non équilibrée: {0:N2}", difference));
                        }
                    }

                    // Validate
                    string updateQuery = @"
                        UPDATE JournalComptable
                        SET EstValide = 1, DateValidation = GETDATE(), ValidePar = @ValidePar
                        WHERE JournalID = @JournalID";

                    using (SqlCommand cmd = new SqlCommand(updateQuery, conn))
                    {
                        cmd.Parameters.AddWithValue("@JournalID", journalID);
                        cmd.Parameters.AddWithValue("@ValidePar", validePar);
                        cmd.ExecuteNonQuery();
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                throw new Exception(string.Format("Erreur validation: {0}", ex.Message), ex);
            }
        }

        // =============================================
        // UTILITY METHODS
        // =============================================

        private decimal ObtenirSoldeCompte(string codeCompte, DateTime? dateDebut, DateTime? dateFin, SqlConnection conn)
        {
            string query = @"
                SELECT ISNULL(ABS(SUM(ec.Debit) - SUM(ec.Credit)), 0)
                FROM EcrituresComptables ec
                INNER JOIN JournalComptable j ON ec.JournalID = j.JournalID
                WHERE ec.CodeCompte = @CodeCompte 
                    AND j.EstValide = 1
                    AND j.DateEcriture BETWEEN @DateDebut AND @DateFin";

            using (SqlCommand cmd = new SqlCommand(query, conn))
            {
                cmd.Parameters.AddWithValue("@CodeCompte", codeCompte);
                cmd.Parameters.AddWithValue("@DateDebut", dateDebut);
                cmd.Parameters.AddWithValue("@DateFin", dateFin);
                object result = cmd.ExecuteScalar();
                return result != null && result != DBNull.Value ? Convert.ToDecimal(result) : 0;
            }
        }

        private decimal ObtenirSoldeClasse(int classe, DateTime? dateDebut, DateTime? dateFin, SqlConnection conn)
        {
            string query = @"
                SELECT ISNULL(ABS(SUM(ec.Debit) - SUM(ec.Credit)), 0)
                FROM EcrituresComptables ec
                INNER JOIN JournalComptable j ON ec.JournalID = j.JournalID
                INNER JOIN PlanComptable pc ON ec.CodeCompte = pc.CodeCompte
                WHERE pc.Classe = @Classe 
                    AND j.EstValide = 1
                    AND j.DateEcriture BETWEEN @DateDebut AND @DateFin";

            using (SqlCommand cmd = new SqlCommand(query, conn))
            {
                cmd.Parameters.AddWithValue("@Classe", classe);
                cmd.Parameters.AddWithValue("@DateDebut", dateDebut);
                cmd.Parameters.AddWithValue("@DateFin", dateFin);
                object result = cmd.ExecuteScalar();
                return result != null && result != DBNull.Value ? Convert.ToDecimal(result) : 0;
            }
        }

        private string DeterminerCompteTresorerie(int? paymentMethodID)
        {
            if (!paymentMethodID.HasValue)
                return "5161";

            if (paymentMethodID.Value == 1)
                return "5161"; // Cash
            else if (paymentMethodID.Value == 2)
                return "5121"; // Bank
            else if (paymentMethodID.Value == 3)
                return "5121"; // Check
            else
                return "5161";
        }

        private string MapperCategorieDepenseAuCompte(string category)
        {
            if (string.IsNullOrEmpty(category))
                return "6125";

            string categoryLower = category.ToLower();

            if (categoryLower.Contains("loyer") || categoryLower.Contains("rent"))
                return "61211";
            else if (categoryLower.Contains("électricité") || categoryLower.Contains("electricity"))
                return "6185";
            else if (categoryLower.Contains("eau") || categoryLower.Contains("water"))
                return "6185";
            else if (categoryLower.Contains("téléphone") || categoryLower.Contains("telephone"))
                return "6156";
            else if (categoryLower.Contains("internet"))
                return "6156";
            else if (categoryLower.Contains("transport"))
                return "6161";
            else if (categoryLower.Contains("carburant") || categoryLower.Contains("fuel"))
                return "6161";
            else if (categoryLower.Contains("fourniture"))
                return "6182";
            else if (categoryLower.Contains("assurance"))
                return "6134";
            else if (categoryLower.Contains("honoraire"))
                return "6136";
            else if (categoryLower.Contains("publicité") || categoryLower.Contains("advertising"))
                return "6145";
            else if (categoryLower.Contains("entretien") || categoryLower.Contains("maintenance"))
                return "6133";
            else if (categoryLower.Contains("bancaire") || categoryLower.Contains("bank"))
                return "6167";
            else
                return "6125";
        }
        /// <summary>
        /// Gets general ledger for a specific account
        /// </summary>
        public List<EcrituresComptables> ObtenirGrandLivreParCompte(string codeCompte, DateTime? dateDebut = null, DateTime? dateFin = null)
        {
            try
            {
                List<EcrituresComptables> ecritures = new List<EcrituresComptables>();

                using (SqlConnection conn = DBHelper.GetConnection())
                {
                    conn.Open();

                    string query = @"
                SELECT 
                    ec.EcritureID,
                    ec.JournalID,
                    ec.CodeCompte,
                    ec.Libelle,
                    ec.Debit,
                    ec.Credit,
                    ec.DateEcriture
                FROM EcrituresComptables ec
                INNER JOIN JournalComptable j ON ec.JournalID = j.JournalID
                WHERE ec.CodeCompte = @CodeCompte
                    AND j.EstValide = 1";

                    if (dateDebut.HasValue)
                        query += " AND j.DateEcriture >= @DateDebut";
                    if (dateFin.HasValue)
                        query += " AND j.DateEcriture <= @DateFin";

                    query += " ORDER BY j.DateEcriture, ec.EcritureID";

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        cmd.Parameters.AddWithValue("@CodeCompte", codeCompte);
                        if (dateDebut.HasValue)
                            cmd.Parameters.AddWithValue("@DateDebut", dateDebut.Value);
                        if (dateFin.HasValue)
                            cmd.Parameters.AddWithValue("@DateFin", dateFin.Value);

                        using (SqlDataReader reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                ecritures.Add(new EcrituresComptables
                                {
                                    EcritureID = reader.GetInt32(0),
                                    JournalID = reader.GetInt32(1),
                                    CodeCompte = reader.GetString(2),
                                    Libelle = reader.GetString(3),
                                    Debit = reader.GetDecimal(4),
                                    Credit = reader.GetDecimal(5),
                                    DateEcriture = reader.GetDateTime(6)
                                });
                            }
                        }
                    }
                }

                return ecritures;
            }
            catch (Exception ex)
            {
                throw new Exception(string.Format("Erreur Grand Livre: {0}", ex.Message), ex);
            }
        }
    }

}