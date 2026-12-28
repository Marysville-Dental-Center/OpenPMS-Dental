// The ERA windows, Display Fields and Preferences can't be opened in a test run (the GUI is not launched), and automatic ERA processing calls the
// auto split through a one-line hook in a shared file. These tests read the sources and check that the hooks are in place, so a merge that drops
// one fails here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.IO;
using System.Text.RegularExpressions;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using ProjectFileTests;

namespace BERATests {
	[TestClass]
	public class WiringTests {
		[TestMethod]
		public void SplitInTheEraPaymentWindow_PutsTheNewClaimBehindTheOriginal() {
			string source=Read("OpenPmsDental","Forms","FormEtrans835ClaimPay.cs");
			StringAssert.Contains(source,"Claims.InsertEraSplitAttach(claimSplit.ClaimNum,_x835.EtransSource.EtransNum,_hx835_Claim.ClpSegmentIndex);");
			Assert.IsFalse(source.Contains("Etrans835Attaches.Insert("),"A row without its place behind the original claim's.");
		}

		[TestMethod]
		public void DeletingAnEra_AndTheNextInsurance_GoByTheClaimsPayments() {
			StringAssert.Contains(Read("OpenPmsDental","Logic","EtransL.cs"),
				"x835.GetStatusForDelete(x835.GetClaimDataList(listHx835_ShortClaims),listHx835_ShortClaimProcs,listEtrans835Attaches);");
			StringAssert.Contains(Read("OpenPmsDental","Forms","FormRpEraAutoProcessed.cs"),"hx835_ShortClaim.ClaimStatus!=\"R\" || !claimRowDataSelected.MayBeProcessed");
		}

		[TestMethod]
		public void EmptyRecd_SaysHowATypedPaymentIsSettled() {
			string window=Read("OpenPmsDental","Forms","FormEtrans835Edit.cs");
			StringAssert.Contains(window,"gridClaimDetails.FuncGetCellToolTip=GetRecdToolTip;");
			StringAssert.Contains(window,"idxCol!=GetIndexColRecd() || gridRow.Cells[idxCol].Text!=\"\" || !((Hx835_Claim)gridRow.Tag).MayBeProcessed(_listHx835_ShortClaimProcs,_listEtrans835Attaches)");
			string report=Read("OpenPmsDental","Forms","FormRpEraAutoProcessed.cs");
			StringAssert.Contains(report,"idxCol==0 && gridRow.Cells[0].Text==\"\" && ((ClaimRowData)gridRow.Tag).MayBeProcessed ? ((ClaimRowData)gridRow.Tag).ToolTipNotEntered");
			foreach(string source in new[] { window,report }) {
				StringAssert.Contains(source,"eraMissing.IsOpen ? EraAmountMissing.GetText(eraMissing) : EraUnlinkedPayments.GetToolTipNotEntered(");
			}
			int indexColumns=report.IndexOf("gridClaims.Columns.Clear();",System.StringComparison.Ordinal);
			StringAssert.StartsWith(report.Substring(report.IndexOf("gridClaims.Columns.Add(",indexColumns,System.StringComparison.Ordinal)),"gridClaims.Columns.Add(new GridColumn(Lan.g(\"TableEtrans835Claims\",\"Recd\")","The tool tip is the first column's.");
			StringAssert.Contains(EraUnlinkedPayments.GetToolTipNotEntered(new Hx835_Claim()),"If it is this one, enter the ERA's check number in the insurance payment");
			StringAssert.EndsWith(EraUnlinkedPayments.GetToolTipNotEntered(new Hx835_Claim { InsPaidNotRead="7O" }),"enter the ERA's check number in the insurance payment. If not, enter it from this ERA, also when it is 0.");
		}

		///<summary>The batch window attaches claims after the payment has its number.</summary>
		[TestMethod]
		public void BatchWindow_UpdatesTheErasOfTheClaimsItAttachesAndDetaches() {
			string window=Read("OpenPmsDental","Forms","FormClaimPayBatch.cs");
			Assert.AreEqual(3,window.Split("ClaimProcs.AttachToPayment(").Length);
			Assert.AreEqual(3,window.Split("Etrans835s.UpdateStatusesForPayment(_claimPayment.ClaimPaymentNum,_claimPayment.CheckNum);").Length);
			Assert.AreEqual(2,window.Split("ClaimProcs.DetachFromPayment(").Length);
			Assert.AreEqual(2,window.Split("Etrans835s.UpdateStatusesForDetached(listClaimPaySplits.Select(x => x.ClaimNum).ToList(),_claimPayment.CheckNum);").Length);
		}

		private static string Read(params string[] arrayParts) {
			return File.ReadAllText(TestDb.FindRepoFile(Path.Combine(arrayParts)));
		}

		[TestMethod]
		public void AutoProcessing_SplitsBeforeTheChecks() {
			string source=Read("OpenPmsDentalBusiness","Data Interface","Etranss.cs");
			int indexMethod=source.IndexOf("public static EraAutomationResult TryAutoProcessEraEob(");
			Assert.IsTrue(indexMethod>=0);
			int indexHook=source.IndexOf("listClaimsPaidToProcess[i]=EraAutoSplit.SplitDeniedProcsIfNeeded(",indexMethod);
			int indexCheck=source.IndexOf("automationResult.CanClaimBeAutoProcessed(",indexMethod);
			int indexImport=source.IndexOf("TryImportEraClaimData(x835,listClaimsPaidToProcess[i],",indexMethod);
			Assert.IsTrue(indexHook>indexMethod,"The auto split hook is missing from TryAutoProcessEraEob.");
			Assert.IsTrue(indexHook<indexCheck && indexCheck<indexImport,"The auto split must run before CanClaimBeAutoProcessed and the import.");
			//Combined review (2026-11-01): the next insurance's claims that hold a split procedure are taken out right after the lookup, before any
			//of them is set to Waiting to Send.
			int indexLookup=source.IndexOf("List<Claim> listSecondaryClaims=Claims.GetPrimaryOrSecondaryClaimsNotReceived(listReceivedClaimProcs);",indexMethod);
			int indexKeep=source.IndexOf("EraAutoSplit.KeepNextInsuranceClaimsOnHold(x835,listSecondaryClaims,listPatients,automationResult);",indexMethod);
			int indexWaiting=source.IndexOf("listSecondaryClaims[i].ClaimStatus=\"W\";",indexMethod);
			Assert.IsTrue(indexLookup>indexImport,"The next-insurance lookup is missing from TryAutoProcessEraEob.");
			Assert.IsTrue(indexLookup<indexKeep && indexKeep<indexWaiting,"The claims of split procedures must be kept on hold before the others wait to send.");
		}

		[TestMethod]
		public void CarcCheck_UsesTheRulesAndReportsWhyNotSplit() {
			string source=Read("OpenPmsDentalBusiness","X12","X835.cs");
			StringAssert.Contains(source,"EraCarcRules.GetMatches(EraCarcRules.GetRulesFromPref(),this)");
			StringAssert.Contains(source,"GetAutoSplitSkipReason(claimPaid)");
			StringAssert.Contains(source,"AppendAutoSplitNotes(stringBuilderAutomationMessage,listAutomationResults)");
			StringAssert.Matches(source,new Regex(@"public partial class EraAutomationResult\s*\{"));
		}

		[TestMethod]
		public void DisplayFields_EraHooks() {
			string source=Read("OpenPmsDentalBusiness","Data Interface","DisplayFields.cs");
			StringAssert.Matches(source,new Regex(@"public partial class DisplayFields\s*\{"));
			StringAssert.Contains(source,"return GetDefaultListEra();");
			StringAssert.Contains(source,"return GetAllAvailableListEra();");
		}

		[TestMethod]
		public void EraWindow_GridFollowsDisplayFields() {
			string source=Read("OpenPmsDental","Forms","FormEtrans835Edit.cs");
			StringAssert.Contains(source,"DisplayFields.GetForEraClaimPaidGrid()");
			StringAssert.Contains(source,"DisplayFields.EraClaimPaid.GetCellText(");
			StringAssert.Contains(source,"Cells[indexColRecd]");
			StringAssert.Contains(source,"gridClaimDetails.HScrollVisible=");//Columns wider than the grid scroll sideways.
			StringAssert.Contains(source,"eraAutomationResult.ListAutoSplitNotes");
			StringAssert.DoesNotMatch(source,new Regex(@"Cells\[0\]\.Text"));
		}

		[TestMethod]
		public void DisplayFieldsWindows_RequiredAndPlaceholderCategories() {
			StringAssert.Contains(Read("OpenPmsDental","Forms","FormDisplayFields.cs"),"DisplayFields.IsRequiredField(DisplayFieldCategoryCur,");
			StringAssert.Contains(Read("OpenPmsDental","Forms","FormDisplayFieldCategories.cs"),"DisplayFields.HasAvailableFields(");
		}

		[TestMethod]
		public void ClaimSelect_WarningsNameExpectedValues() {
			string source=Read("OpenPmsDental","Forms","FormEtrans835ClaimSelect.cs");
			StringAssert.Contains(source,"EraClaimMismatch.GetClaimFeeMismatchMessage(");
			StringAssert.Contains(source,"EraClaimMismatch.GetDateOfServiceMismatchMessage(");
			StringAssert.Contains(source,"EraClaimMismatch.GetSplitClaimFeeMismatchMessage(");
			StringAssert.DoesNotMatch(source,new Regex("Claim fee on claim does not match ERA. Continue anyway"));
		}

		[TestMethod]
		public void Preferences_AutoSplitCheckboxAndValidation() {
			string source=Read("OpenPmsDental","User Controls","Preferences","UserControlManageGeneral.cs");
			StringAssert.Contains(source,"EraAutoSplit.IsEnabled()");
			StringAssert.Contains(source,"EraAutoSplit.SetEnabled(");
			StringAssert.Contains(source,"EraCarcRules.IsValid(textEraNoAutoProcessCarcCodes.Text");
			StringAssert.Contains(source,"EraCarcRules.GetSyntaxHelp()");
			string designer=Read("OpenPmsDental","User Controls","Preferences","UserControlManageGeneral.Designer.cs");
			StringAssert.Contains(designer,"this.groupBoxERA.Controls.Add(this.checkEraAutoSplitCarcDenials);");
			StringAssert.Contains(designer,"\"Auto split ERAs with CARC denial codes listed above\"");
		}

		[TestMethod]
		public void AutoProcessedReport_ShowsCarcHold() {
			string source=Read("OpenPmsDental","Forms","FormRpEraAutoProcessed.cs");
			StringAssert.Contains(source,"\"CARC Hold\"");
			StringAssert.Contains(source,"EraCarcRules.GetMatches(listEraCarcRules,hx835_Claim)");
		}

		[TestMethod]
		public void NewFiles_AreCompiled() {
			//The evaluated items, so the check holds for the classic project file and the SDK-style one of the .NET 10 move alike.
			ProjectFile.Load(TestDb.FindRepoFile(Path.Combine("OpenPmsDentalBusiness","OpenPmsDentalBusiness.csproj")))
				.AssertCompiles(@"Data Interface\DisplayFields.Era.cs",@"X12\EraAutoSplit.cs",@"X12\EraCarcRules.cs",@"X12\EraClaimMismatch.cs");
		}
	}
}
