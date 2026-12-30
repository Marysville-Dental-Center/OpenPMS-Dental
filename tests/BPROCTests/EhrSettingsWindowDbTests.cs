// EHR Settings: the default encounter code and the default pregnancy code are shown as they are stored, and Save without a change keeps them, for every kind of code that the window can store. Made-up codes only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class EhrSettingsWindowDbTests {
		///<summary>In each of the code tables, with a description.</summary>
		private const string CODE="TESTC1";
		private const string CODE_RECOMMENDED="TESTC2";
		private const string DESCRIPTION="Synthetic description";
		private const string MISSING="TESTC9";
		private static readonly (string Table,string ColumnCode)[] _arrayTables=new[] { ("snomed","SnomedCode"),("cpt","CptCode"),("hcpcs","HcpcsCode"),("icd9","ICD9Code"),("icd10","Icd10Code"),("procedurecode","ProcCode") };
		private Dictionary<PrefName,string> _dictPrefsBefore=new Dictionary<PrefName,string>();

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			foreach(PrefName prefName in new[] { PrefName.CQMDefaultEncounterCodeValue,PrefName.CQMDefaultEncounterCodeSystem,PrefName.PregnancyDefaultCodeValue,PrefName.PregnancyDefaultCodeSystem }) {
				_dictPrefsBefore[prefName]=PrefC.GetString(prefName);
			}
			foreach(string code in new[] { CODE,CODE_RECOMMENDED }) {
				Snomeds.Insert(new Snomed { SnomedCode=code,Description=DESCRIPTION });
			}
			Cpts.Insert(new Cpt { CptCode=CODE,Description=DESCRIPTION,VersionIDs="" });
			Hcpcses.Insert(new Hcpcs { HcpcsCode=CODE,DescriptionShort=DESCRIPTION });
			ICD9s.Insert(new ICD9 { ICD9Code=CODE,Description=DESCRIPTION });
			Icd10s.Insert(new Icd10 { Icd10Code=CODE,Description=DESCRIPTION,IsCode="1" });
			ProcedureCodeT.CreateProcCode(CODE);
			DataCore.NonQ("UPDATE procedurecode SET Descript='"+DESCRIPTION+"' WHERE ProcCode='"+CODE+"'");
			foreach(string oid in new[] { CqmCatalog.OID_PREGNANCY,CqmCatalog.GetQualifyingEncounterValueSets()[0].Oid }) {
				DataCore.NonQ("INSERT INTO ehrcode (MeasureIds,ValueSetName,ValueSetOID,QDMCategory,CodeValue,Description,CodeSystem,CodeSystemOID) VALUES ('','Synthetic','"+oid+"','','"+CODE_RECOMMENDED+"','"
					+DESCRIPTION+"','SNOMEDCT','')");
			}
			ICD9s.RefreshCache();
			Cache.Refresh(InvalidType.ProcCodes);
			EhrCodes.UpdateList();
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_dictPrefsBefore.Count==0) {
				return;
			}
			foreach((string table,string columnCode) in _arrayTables) {
				DataCore.NonQ("DELETE FROM "+table+" WHERE "+columnCode+" IN ('"+CODE+"','"+CODE_RECOMMENDED+"')");
			}
			DataCore.NonQ("DELETE FROM ehrcode WHERE CodeValue='"+CODE_RECOMMENDED+"'");
			ICD9s.RefreshCache();
			Cache.Refresh(InvalidType.ProcCodes);
			EhrCodes.UpdateList();
			_dictPrefsBefore.ToList().ForEach(x => Prefs.UpdateString(x.Key,x.Value));
		}

		private static void Store(string encounterSystem,string encounterCode,string pregnancySystem,string pregnancyCode) {
			Prefs.UpdateString(PrefName.CQMDefaultEncounterCodeSystem,encounterSystem);
			Prefs.UpdateString(PrefName.CQMDefaultEncounterCodeValue,encounterCode);
			Prefs.UpdateString(PrefName.PregnancyDefaultCodeSystem,pregnancySystem);
			Prefs.UpdateString(PrefName.PregnancyDefaultCodeValue,pregnancyCode);
		}

		private static string GetStored() {
			Prefs.RefreshCache();
			return string.Join(" ",new[] { PrefName.CQMDefaultEncounterCodeSystem,PrefName.CQMDefaultEncounterCodeValue,PrefName.PregnancyDefaultCodeSystem,PrefName.PregnancyDefaultCodeValue }.Select(x => PrefC.GetString(x)));
		}

		///<summary>What the window shows of one of the two codes: the entry chosen in the list, or the code beside it; and its description.</summary>
		private static string GetShown(FormEhrSettings formEhrSettings,string name) {
			ComboBox comboBox=WindowRig.Get<ComboBox>(formEhrSettings,"combo"+name+"Codes");
			return (comboBox.SelectedIndex==-1 ? "" : comboBox.SelectedItem+" in the list ")+WindowRig.Get<TextBox>(formEhrSettings,"text"+name+"CodeValue").Text+": "
				+WindowRig.Get<TextBox>(formEhrSettings,"text"+name+"CodeDescript").Text;
		}

		private static void InWindow(Action<FormEhrSettings> action) {
			List<string> listMessages=WindowRig.Run(() => {
				using FormEhrSettings formEhrSettings=new FormEhrSettings();
				Assert.AreNotEqual(IntPtr.Zero,formEhrSettings.Handle);
				WindowRig.Call(formEhrSettings,"FormEhrSettings_Load");
				action(formEhrSettings);
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		///<summary>A code outside the recommended ones was shown as "none", and Save stored "none" over it.</summary>
		[TestMethod]
		public void ADefaultCode_IsShown_AndSaveKeepsIt() {
			string[] arrayEncounter={ "CDT","CPT","SNOMEDCT","HCPCS" };
			string[] arrayPregnancy={ "ICD9CM","ICD10CM","SNOMEDCT" };
			for(int i=0;i<arrayEncounter.Length;i++) {
				foreach(string code in new[] { CODE,MISSING }) {//one that its table does not have (any more) is no reason to lose it
					string pregnancySystem=arrayPregnancy[i%arrayPregnancy.Length];
					Store(arrayEncounter[i],code,pregnancySystem,code);
					string stored=GetStored();
					InWindow(formEhrSettings => {
						foreach(string name in new[] { "Enc","Preg" }) {
							Assert.AreEqual(code+": "+(code==CODE ? DESCRIPTION : ""),GetShown(formEhrSettings,name),stored);
							Assert.IsTrue(WindowRig.Get<Label>(formEhrSettings,"label"+name+"Warning").Text!="");
						}
						WindowRig.Call(formEhrSettings,"butSave_Click");
						Assert.AreEqual(DialogResult.OK,formEhrSettings.DialogResult);
					});
					Assert.AreEqual(stored,GetStored());
				}
			}
		}

		[TestMethod]
		public void ARecommendedCode_AndNone_AreChosenInTheList() {
			Store("SNOMEDCT",CODE_RECOMMENDED,"SNOMEDCT",CODE_RECOMMENDED);
			string stored=GetStored();
			InWindow(formEhrSettings => {
				foreach(string name in new[] { "Enc","Preg" }) {
					Assert.AreEqual(CODE_RECOMMENDED+" in the list : "+DESCRIPTION,GetShown(formEhrSettings,name));
				}
				WindowRig.Call(formEhrSettings,"butSave_Click");
			});
			Assert.AreEqual(stored,GetStored());
			foreach(string none in new[] { "none","" }) {
				Store("",none,"",none);
				InWindow(formEhrSettings => {
					Assert.AreEqual("none in the list : ",GetShown(formEhrSettings,"Enc"));
					Assert.AreEqual("none in the list : ",GetShown(formEhrSettings,"Preg"));
					WindowRig.Call(formEhrSettings,"butSave_Click");
				});
				Assert.AreEqual(" none  none",GetStored());
			}
		}

		///<summary>The Encounter Tool can store another default, and the window reads it again.</summary>
		[TestMethod]
		public void AfterTheEncounterTool_NothingOfTheCodeBeforeIsLeft() {
			Store("CPT",CODE,"","none");
			InWindow(formEhrSettings => {
				Store("SNOMEDCT",CODE_RECOMMENDED,"","none");
				WindowRig.Get<ComboBox>(formEhrSettings,"comboEncCodes").Items.Clear();
				WindowRig.Call(formEhrSettings,"FillDefaultEncCode");
				Assert.AreEqual(CODE_RECOMMENDED+" in the list : "+DESCRIPTION,GetShown(formEhrSettings,"Enc"));
			});
		}
	}
}
