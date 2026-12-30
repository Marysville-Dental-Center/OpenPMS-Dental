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
			["FormClaimPayList.Reads.cs"]=1,//0 is all to the OpenPMS API, which knows what the user may see
			["FormDepositEdit.cs"]=2,//the bank account of the clinic
			["FormDepositEdit.Reads.cs"]=1,//0 is all to the OpenPMS API, which knows what the user may see
			["FormDeposits.Reads.cs"]=1,//no clinics are sent for All, for the same reason
			["FormEtrans835s.cs"]=3,//EtransL.GetEraDataFiltered
			["FormEtrans835s.Reads.cs"]=1,//no clinics are sent for All: 0 is all to the OpenPMS API, which knows what the user may see
			["FormTsiHistory.cs"]=1,//no clinics for All, but those of the user for one who is limited (ListClinicNumsToShow)
			["FormRpEraAutoProcessed.cs"]=3,//EtransL.GetEraDataFiltered
			["FormRpInsPayPlansPastDue.cs"]=5,//two of them for the rows of the OpenPMS API, which knows what the user may see
			["FormTrackNext.SchedulingReleases.cs"]=1,//0 is every clinic to the OpenPMS API; the list of planned appointments limits it
			["FrmReferralSelect.xaml.cs"]=2,
			["FormLabCases.cs"]=2,//the second: All asks the OpenPMS API for no clinic, and it gives those of the user
			["FormPayPlanTemplates.cs"]=2,
			//Reports that ask for a clinic when none is chosen, or say in the heading what is chosen. Their All has the hidden clinics and what has no clinic.
			["FormRpClaimNotSent.cs"]=1,
			["FormRpInsPendingSupplementals.cs"]=1,
			["FormRpPatPortionUncollected.cs"]=1,
			["FormRpProcNotBilledIns.cs"]=1,
			["FormRpProcNote.cs"]=6,
			["FormRpProcedures.cs"]=1,
			["FormRpUdsPlus.cs"]=2,//no clinics are sent for All: the OpenPMS API takes all that the user may see
			["FormRpUnfinalizedInsPay.cs"]=1,
			//Reports with a list of clinics of their own, whose query takes Clinics.GetClinicNumsOfAll for All; the last adds 0 itself.
			["FormRpBrokenAppointments.cs"]=0,
			["FormRpCustomAging.cs"]=0,
			["FormRpProviderPayroll.cs"]=0,
			["FormRpTreatPlanPresentationStatistics.cs"]=0,
			["FormRpUnearnedIncome.cs"]=0,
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
			Dictionary<string,int> dictAllowed=_dictRight;
			List<string> listProblems=dictFound.Where(x => !dictAllowed.TryGetValue(x.Key,out int count) || count!=x.Value)
				.Select(x => x.Key+": "+x.Value+" uses of what the clinic box has selected (0: a list of clinics of its own), the lists of this test have "
					+(dictAllowed.TryGetValue(x.Key,out int countAllowed) ? countAllowed.ToString() : "none")
					+". For what a list shows take ListClinicNumsLimit or ListClinicNumsToShow.")
				.Concat(dictAllowed.Keys.Where(x => !dictFound.ContainsKey(x)).Select(x => x+": no such use any more; take it out of the list.")).ToList();
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems));
		}

		///<summary>A list that takes All away for the preference Enterprise Appointment Lists still offers what has no clinic to everybody (SetWithoutAll).</summary>
		[TestMethod]
		public void AListWithoutAll_StillOffersNoClinic() {
			List<string> listTexts=Directory.EnumerateFiles(Path.Combine(FixtureFolder.RepoRoot(),"OpenPmsDental"),"*.cs",SearchOption.AllDirectories)
				.Where(x => !Regex.IsMatch(x,@"[\\/](obj|bin)[\\/]")).Select(x => File.ReadAllText(x)).Where(x => x.Contains("PrefName.EnterpriseApptList")).ToList();
			Assert.AreEqual(5,listTexts.Count(x => Regex.IsMatch(x,@"PrefName\.EnterpriseApptList\)\)\s*\{\s*comboClinic\w*\.SetWithoutAll\(\);")));
			Assert.AreEqual(0,listTexts.Count(x => Regex.IsMatch(x,@"PrefName\.EnterpriseApptList\)\)\s*\{\s*comboClinic\w*\.IncludeAll")));
		}

		///<summary>"All" in the clinic box of a report counts hidden clinics and what has no clinic (owner, 2026-12-27).</summary>
		[TestMethod]
		public void AReportsClinicBoxForSeveral_CountsHiddenClinicsInAll() {
			List<string> listBoxes=Directory.EnumerateFiles(Path.Combine(FixtureFolder.RepoRoot(),"OpenPmsDental"),"FormRp*.designer.cs",SearchOption.AllDirectories)
				.Where(x => !Regex.IsMatch(x,@"[\\/](obj|bin)[\\/]")).SelectMany(x => GetBoxesWithAll(x,File.ReadAllText(x)).Select(y => Path.GetFileName(x)+" "+y+" "
					+Regex.IsMatch(File.ReadAllText(x),@"\b"+y+@"\.IsMultiSelect\s*=\s*true")+" "+Regex.IsMatch(File.ReadAllText(x),@"\b"+y+@"\.IncludeHiddenInAll\s*=\s*true"))).ToList();
			Assert.IsTrue(listBoxes.Count(x => x.EndsWith(" True True",StringComparison.Ordinal))>8,"The clinic boxes of the reports were not found: "+string.Join(", ",listBoxes));
			Assert.AreEqual("",string.Join(", ",listBoxes.Where(x => x.EndsWith(" True False",StringComparison.Ordinal))));
		}

		///<summary>Rows of earlier versions and imports have -1 for no clinic. Clinics.GetInClinics and GetAndInClinics know it, so no report and no graph writes its own condition for a list of
		///clinics (docs/port-notes/REPORTS-ALL.md).</summary>
		[TestMethod]
		public void AReportsQuery_AsksForClinicsWithTheSharedCondition() {
			List<string> listFiles=new[] { "OpenPmsDentalBusiness/Reports","OpenPmsDentalGraph","OpenPmsDental/Forms Reports" }
				.SelectMany(x => Directory.EnumerateFiles(Path.Combine(FixtureFolder.RepoRoot(),x),"*.cs",SearchOption.AllDirectories)).Where(x => !Regex.IsMatch(x,@"[\\/](obj|bin)[\\/]")).ToList();
			Assert.IsTrue(listFiles.Count(x => File.ReadAllText(x).Contains("InClinics("))>20,"The reports were not found.");
			Assert.AreEqual("",string.Join(", ",listFiles.Where(x => HasOwnCondition(File.ReadAllText(x))).Select(x => Path.GetFileName(x))));
			Assert.IsTrue(HasOwnCondition("command+=\"AND patient.ClinicNum IN (\"+string.Join(\",\",listClinicNums)+\")\";"));
			Assert.IsFalse(HasOwnCondition("command+=Clinics.GetAndInClinics(\"patient.ClinicNum\",listClinicNums);"));
		}

		private static bool HasOwnCondition(string text) {
			return Regex.IsMatch(text,@"ClinicNum\)*(?:,0\))?\s*(?:NOT\s+)?IN\s*\(",RegexOptions.IgnoreCase);
		}

		///<summary>A report with its own list of clinics and "All" beside it, that does not take the clinics of All from the shared function.</summary>
		private static bool HasOwnListOfClinics(string file,string text) {
			return Regex.IsMatch(file,@"[\\/]FormRp\w+\.cs$") && Regex.IsMatch(text,@"\bcheck\w*(?:All\w*Clin|Clin\w*All)\w*\.Checked") && !Regex.IsMatch(text,@"\bClinics\.GetClinic(Num)?sOfAll\(");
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
