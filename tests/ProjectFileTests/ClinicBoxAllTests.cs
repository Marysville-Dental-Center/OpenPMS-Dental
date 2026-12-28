// "All" in a clinic box means the clinics that the user may see (docs/decisions/owner-questions.md, 2026-12-27). A list takes it from the box (ListClinicNumsLimit, ListClinicNumsToShow) or
// from Clinics.GetClinicNumsOfAll, never from the number or the list that the box has selected: that number is -2 for All, and the list leaves out 0. This test reads the source of every
// window whose clinic box offers All and fails for a new use; the uses that are right are written here with their reason.
// Source scan only: no database, no build output.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ProjectFileTests {
	[TestClass]
	public class ClinicBoxAllTests {
		///<summary>Uses that stay: file name and the number of them; 0 for a report with a list of clinics of its own instead of the box.</summary>
		private static readonly Dictionary<string,int> _dictRight=new Dictionary<string,int>(StringComparer.Ordinal) {
			//What the box says is changed or made, not what a list shows.
			["FormAdvertisingPatientList.cs"]=2,//who gets a mass e-mail or postcard
			["FormBillingOptions.cs"]=16,//the settings kept for a clinic, and for whom statements are made
			["FormFeeSchedTools.cs"]=4,//the fees that are changed
			["FormPatientStatusTool.cs"]=3,//the patients whose status is changed
			["FormPharmacyEdit.cs"]=2,//the clinics of the pharmacy
			["FormProcCodeEditMore.cs"]=2,//the fees that are changed
			//Settings of an office, and lists of setup.
			["FormDunningSetup.cs"]=4,//reads only the clinics of the user already
			["FormOperatories.cs"]=5,
			["FrmFeeSchedNotes.xaml.cs"]=2,
			//The practice has a setting of its own for exactly this: PatientSelectFilterRestrictedClinics.
			["FrmPatientSelect.xaml.cs"]=4,
			//All is asked about, and Clinics.GetClinicNumsOfAll or a list limited by it decides.
			["FormCardTransactions.cs"]=2,//the clinics of the user that the card portal knows
			["FormDepositEdit.cs"]=2,//the bank account of the clinic
			["FormEtrans835s.cs"]=3,//EtransL.GetEraDataFiltered
			["FormRpEraAutoProcessed.cs"]=3,//EtransL.GetEraDataFiltered
			["FormRpInsPayPlansPastDue.cs"]=3,
			["FormTrackNext.SchedulingReleases.cs"]=1,//0 is every clinic to the OpenPMS API; the list of planned appointments limits it
			["FrmReferralSelect.xaml.cs"]=2,
			["FormLabCases.cs"]=1,
			["FormPayPlanTemplates.cs"]=2,
			//Reports with a list of clinics of their own, whose query takes Clinics.GetClinicNumsOfAll for All; the last adds 0 itself.
			["FormRpBrokenAppointments.cs"]=0,
			["FormRpCustomAging.cs"]=0,
			["FormRpProviderPayroll.cs"]=0,
			["FormRpTreatPlanPresentationStatistics.cs"]=0,
			["FormRpUnearnedIncome.cs"]=0,
		};

		///<summary>Reports whose All is limited to the user's clinics already but leaves out what has no clinic. How a report shows that is the owner's question (it changes the totals of
		///a user who is limited to clinics); with the answer this list gets empty.</summary>
		private static readonly Dictionary<string,int> _dictReportsToDecide=new Dictionary<string,int>(StringComparer.Ordinal) {
			["FormRpClaimNotSent.cs"]=3,
			["FormRpDPPOvercharged.cs"]=1,
			["FormRpInsPendingSupplementals.cs"]=1,
			["FormRpOutstandingIns.cs"]=1,
			["FormRpPatPortionUncollected.cs"]=3,
			["FormRpProcNotBilledIns.cs"]=2,
			["FormRpProcNote.cs"]=6,
			["FormRpProcOverpaid.cs"]=1,
			["FormRpProcedures.cs"]=1,
			["FormRpTreatmentFinder.cs"]=1,
			["FormRpUdsPlus.cs"]=1,
			["FormRpUnfinalizedInsPay.cs"]=2,
			//With a list of clinics of their own, and "All" beside it: 0 uses of a clinic box.
			["FormRpActivePatients.cs"]=0,
			["FormRpAdjSheet.cs"]=0,
			["FormRpAppointments.cs"]=0,
			["FormRpHiddenPaySplits.cs"]=0,
			["FormRpInsOverpaid.cs"]=0,
			["FormRpNetProdDetail.cs"]=0,
			["FormRpPayPlans.cs"]=0,
			["FormRpPaySheet.cs"]=0,
			["FormRpPresentedTreatmentProduction.cs"]=0,
			["FormRpProcSheet.cs"]=0,
			["FormRpProdGoal.cs"]=0,
			["FormRpProdInc.cs"]=0,
			["FormRpRouting.cs"]=0,
			["FormRpWriteoffSheet.cs"]=0,
		};

		[TestMethod]
		public void NoWindow_TakesTheNumberOfAll_ForAList() {
			string root=FixtureFolder.RepoRoot();
			List<string> listFiles=new[] { "OpenPmsDental","WpfControlsOD" }.SelectMany(x => Directory.EnumerateFiles(Path.Combine(root,x),"*.*",SearchOption.AllDirectories))
				.Where(x => !Regex.IsMatch(x,@"[\\/](obj|bin)[\\/]") && (x.EndsWith(".cs",StringComparison.Ordinal) || x.EndsWith(".xaml",StringComparison.Ordinal))).ToList();
			Dictionary<string,List<string>> dictBoxes=new Dictionary<string,List<string>>(StringComparer.OrdinalIgnoreCase);
			foreach(string file in listFiles) {
				List<string> listBoxes=GetBoxesWithAll(file,File.ReadAllText(file));
				if(listBoxes.Count>0) {
					dictBoxes[Regex.Replace(file,@"(\.designer\.cs|\.xaml)$","",RegexOptions.IgnoreCase)]=listBoxes;
				}
			}
			Assert.IsTrue(dictBoxes.Count>30,"The windows with a clinic box were not found: "+dictBoxes.Count);
			SortedDictionary<string,int> dictFound=new SortedDictionary<string,int>(StringComparer.Ordinal);
			foreach(string file in listFiles.Where(x => x.EndsWith(".cs",StringComparison.Ordinal) && !x.EndsWith(".designer.cs",StringComparison.OrdinalIgnoreCase))) {
				string stem=Regex.Replace(file,@"(\.xaml)?\.cs$","");
				//A window may have parts: FormTrackNext.SchedulingReleases.cs belongs to FormTrackNext.
				List<string> listBoxes=dictBoxes.Where(x => stem.Equals(x.Key,StringComparison.OrdinalIgnoreCase) || stem.StartsWith(x.Key+".",StringComparison.OrdinalIgnoreCase))
					.SelectMany(x => x.Value).ToList();
				string text=File.ReadAllText(file);
				int count=listBoxes.Count==0 ? 0 : CountUses(text,listBoxes);
				if(count>0 || HasOwnListOfClinics(file,text)) {
					dictFound[Path.GetFileName(file)]=count;
				}
			}
			Dictionary<string,int> dictAllowed=_dictRight.Concat(_dictReportsToDecide).ToDictionary(x => x.Key,x => x.Value,StringComparer.Ordinal);
			List<string> listProblems=dictFound.Where(x => !dictAllowed.TryGetValue(x.Key,out int count) || count!=x.Value)
				.Select(x => x.Key+": "+x.Value+" uses of what the clinic box has selected (0: a list of clinics of its own), the lists of this test have "
					+(dictAllowed.TryGetValue(x.Key,out int countAllowed) ? countAllowed.ToString() : "none")
					+". For what a list shows take ListClinicNumsLimit or ListClinicNumsToShow.")
				.Concat(dictAllowed.Keys.Where(x => !dictFound.ContainsKey(x)).Select(x => x+": no such use any more; take it out of the list.")).ToList();
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems));
		}

		///<summary>Most queries take an empty list of clinics for no limit, so a report with a list of its own asks first whether the user has any.</summary>
		[TestMethod]
		public void AReportWithItsOwnListOfClinics_AsksWhetherTheUserHasAny() {
			List<string> listFiles=Directory.EnumerateFiles(Path.Combine(FixtureFolder.RepoRoot(),"OpenPmsDental"),"FormRp*.cs",SearchOption.AllDirectories)
				.Where(x => !Regex.IsMatch(x,@"[\\/](obj|bin)[\\/]")).ToList();
			List<string> listOwn=listFiles.Where(x => HasOwnListOfClinics(x,File.ReadAllText(x))).ToList();
			Assert.IsTrue(listOwn.Count>10,"The reports with a list of clinics were not found: "+listOwn.Count);
			Assert.AreEqual("",string.Join(", ",listOwn.Where(x => !File.ReadAllText(x).Contains("Clinics.HasNone(")).Select(x => Path.GetFileName(x))
				.Where(x => !_dictRight.ContainsKey(x) && x!="FormRpPayPlans.cs")));//those of _dictRight show what has no clinic; the other wants a clinic chosen in any case
		}

		///<summary>A report with its own list of clinics and "All" beside it, that does not take the clinics of All from the shared function.</summary>
		private static bool HasOwnListOfClinics(string file,string text) {
			return Regex.IsMatch(file,@"[\\/]FormRp\w+\.cs$") && Regex.IsMatch(text,@"\bcheck\w*(?:All\w*Clin|Clin\w*All)\w*\.Checked") && !text.Contains("GetClinicNumsOfAll(");
		}

		private static List<string> GetBoxesWithAll(string file,string text) {
			if(file.EndsWith(".xaml",StringComparison.OrdinalIgnoreCase)) {
				return Regex.Matches(text,@"<ui:ComboClinic\b[^>]*>").Cast<Match>().Where(x => x.Value.Contains("IncludeAll=\"True\""))
					.Select(x => Regex.Match(x.Value,@"x:Name=""(\w+)""").Groups[1].Value).ToList();
			}
			if(!file.EndsWith(".designer.cs",StringComparison.OrdinalIgnoreCase)) {
				return new List<string>();
			}
			return Regex.Matches(text,@"(\w+)\s*=\s*new (?:OpenPmsDental\.)?UI\.ComboBoxClinicPicker\(\)").Cast<Match>().Select(x => x.Groups[1].Value)
				.Where(x => Regex.IsMatch(text,@"\b"+x+@"\.IncludeAll\s*=\s*true")).ToList();
		}

		///<summary>How often the code reads what one of these boxes has selected. Setting it does not count, nor does a comment.</summary>
		private static int CountUses(string text,List<string> listBoxes) {
			return Regex.Matches(Regex.Replace(text,@"//.*",""),@"\b(?:"+string.Join("|",listBoxes)+@")\.(?:ClinicNumSelected|IsAllSelected|ListClinicNumsSelected)\b(?!\s*=(?!=))").Count;
		}

		[TestMethod]
		public void AMadeUpUse_IsFound() {
			CollectionAssert.AreEqual(new List<string> { "comboClinic" },GetBoxesWithAll("FormA.designer.cs","this.comboClinic = new OpenPmsDental.UI.ComboBoxClinicPicker();\r\n"
				+"this.comboOther = new OpenPmsDental.UI.ComboBoxClinicPicker();\r\nthis.comboClinic.IncludeAll = true;"));
			CollectionAssert.AreEqual(new List<string> { "comboClinic" },GetBoxesWithAll("FrmA.xaml","<ui:ComboClinic x:Name=\"comboClinic\" IncludeAll=\"True\"/><ui:ComboClinic x:Name=\"b\"/>"));
			List<string> listBoxes=new List<string> { "comboClinic" };
			Assert.AreEqual(3,CountUses("a=comboClinic.ClinicNumSelected; if(comboClinic.IsAllSelected==true) {}\r\nb=comboClinic.ListClinicNumsSelected;//comboClinic.ClinicNumSelected",listBoxes));
			Assert.AreEqual(0,CountUses("comboClinic.ClinicNumSelected=3; comboClinic.IsAllSelected = true; a=comboClinic.ListClinicNumsLimit; b=comboOther.ClinicNumSelected;",listBoxes));
		}
	}
}
