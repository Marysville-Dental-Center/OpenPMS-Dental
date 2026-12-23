// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, section 11): a patient's allergies, problems and medications, the practice's lists of them, family history, vital
// signs, reconciliation and imports through the OpenPMS API: what is sent, what the rows hold afterwards, a refusal, and the direct code while the area is off.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClinicalHealthTests {
		private ClinicalKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new ClinicalKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		#region Rows
		///<summary>One plain table through its business class: added, one column changed, changed elsewhere, deleted.</summary>
		private void Walk<T>(T row,Func<T,long> funcInsert,Action<T> actionChange,Action<T,T> actionUpdate,Action<T> actionDelete,string columnChanged) where T:B.TableBase,new() {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			string name=typeof(T).Name;
			long key=funcInsert(row);
			Assert.AreEqual(key,apiRowTable.FieldKey.GetValue(row),name+": the new key is put into the row.");
			CollectionAssert.AreEqual(new[] { "POST "+apiRowTable.Collection },_kit.TakeRequests(),name);
			T rowOld=SetupListsKit.Copy(row);
			actionChange(row);
			actionUpdate(row,rowOld);
			CollectionAssert.AreEqual(new[] { columnChanged },_kit.GetBody().Select(x => x.Key).ToList(),name);
			string path=apiRowTable.Collection+"/"+key;
			CollectionAssert.AreEqual(new[] { "GET "+path,"PUT "+path },_kit.TakeRequests(),name);
			T rowNew=SetupListsKit.Copy(row);
			actionChange(rowNew);
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => actionUpdate(rowNew,rowOld),name+": someone else changed it since the window opened.");
			CollectionAssert.AreEqual(new[] { "GET "+path },_kit.TakeRequests(),name);
			actionDelete(row);
			Assert.IsNull(_kit.Rows.Get(apiRowTable,key),name);
			CollectionAssert.AreEqual(new[] { "GET "+path,"DELETE "+path },_kit.TakeRequests(),name);
		}

		[TestMethod]
		public void PlainTables_Routed_EveryWriterThroughTheApi_WithNoDatabase() {
			Walk(new B.Allergy { PatNum=5,AllergyDefNum=3,StatusIsActive=true },B.Allergies.Insert,x => x.Reaction+="Rash",(x,y) => B.Allergies.Update(x,y),
				x => B.Allergies.Delete(x.AllergyNum),"Reaction");
			Walk(new B.AllergyDef { Description="Latex" },B.AllergyDefs.Insert,x => x.Description+="s",(x,y) => B.AllergyDefs.Update(x,y),x => B.AllergyDefs.Delete(x.AllergyDefNum),
				"Description");
			Walk(new B.Disease { PatNum=5,DiseaseDefNum=4 },B.Diseases.Insert,x => x.PatNote+="n",B.Diseases.Update,B.Diseases.Delete,"PatNote");
			Walk(new B.MedicationPat { PatNum=5,MedDescript="Example 5 mg" },B.MedicationPats.Insert,x => x.PatNote+="n",(x,y) => B.MedicationPats.Update(x,y),B.MedicationPats.Delete,
				"PatNote");
			Walk(new B.Medication { MedName="Example",RxCui=12 },B.Medications.Insert,x => x.MedName+="n",(x,y) => B.Medications.Update(x,y),B.Medications.Delete,"MedName");
			Walk(new B.FamilyHealth { PatNum=5,DiseaseDefNum=4,PersonName="Alex",Relationship=B.FamilyRelationship.Sibling },B.FamilyHealths.Insert,x => x.PersonName+="a",
				(x,y) => HealthSaves.SaveRow(x,y,isNew:false),x => B.FamilyHealths.Delete(x.FamilyHealthNum),"PersonName");
		}

		[TestMethod]
		public void SaveRow_NothingChanged_SendsNothing_AndSaysSo() {
			B.Allergy allergy=new B.Allergy { PatNum=5,AllergyDefNum=3 };
			Assert.IsTrue(HealthSaves.SaveRow(allergy,allergy.Copy(),isNew:true));
			_kit.TakeRequests();
			Assert.IsFalse(HealthSaves.SaveRow(allergy,allergy.Copy(),isNew:false),"The window then writes the line the program always wrote.");
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void AllergyChangedToAnotherDefinition_IsSent() {
			B.Allergy allergy=new B.Allergy { PatNum=5,AllergyDefNum=3,StatusIsActive=true };
			B.Allergies.Insert(allergy);
			B.Allergy allergyOld=allergy.Copy();
			allergy.AllergyDefNum=8;
			B.Allergies.Update(allergy,allergyOld);
			ClinicalKit.AssertJson("{\"AllergyDefNum\":8}",_kit.GetBody());
		}

		[TestMethod]
		public void DiseaseDef_Insert_MayRepeatAName_AndGetsItsPlace() {
			B.DiseaseDef diseaseDef=new B.DiseaseDef { DiseaseName="Asthma",ItemOrder=0 };
			_kit.Api.Serve(ApiRowTables.Get<B.DiseaseDef>().Create!,call => {
				JsonObject jsonObject=ClinicalKit.ToJson(new B.DiseaseDef { DiseaseDefNum=901,DiseaseName=(string)call.Body["DiseaseName"]!,ItemOrder=14 });
				return jsonObject;
			});
			Assert.AreEqual(901,B.DiseaseDefs.Insert(diseaseDef));
			Assert.AreEqual(14,diseaseDef.ItemOrder);
			Assert.IsTrue((bool)_kit.GetBody()["AllowSameName"]!);
		}

		[TestMethod]
		public void DiseaseDefs_SavedAsOneList_InTheirOrder_AndNoOrderIsFixedWhileReading() {
			ApiRowTable apiRowTable=ApiRowTables.Get<B.DiseaseDef>();
			B.DiseaseDef MakeDef(string name,int itemOrder) {
				B.DiseaseDef diseaseDef=new B.DiseaseDef { DiseaseName=name,ItemOrder=itemOrder,ICD9Code="",Icd10Code="",SnomedCode="" };
				diseaseDef.DiseaseDefNum=_kit.Rows.Add(apiRowTable,ClinicalKit.ToJson(diseaseDef));
				return diseaseDef;
			}
			List<B.DiseaseDef> listOld=new List<B.DiseaseDef> { MakeDef("Asthma",0),MakeDef("Diabetes",1),MakeDef("Gout",2) };
			List<B.DiseaseDef> listNew=listOld.Select(x => x.Copy()).ToList();
			listNew.RemoveAt(1);
			listNew[1].ItemOrder=0;
			listNew[0].ItemOrder=1;
			listNew.Add(new B.DiseaseDef { DiseaseName="Anemia",ItemOrder=2 });
			B.DiseaseDefs.Sync(listNew,listOld);
			CollectionAssert.AreEqual(new[] { "GET /diseasedefs/All","PUT /diseasedefs" },_kit.TakeRequests());
			CollectionAssert.AreEqual(new[] { "Gout","Asthma","Anemia" },_kit.Rows.GetAll(apiRowTable).Select(x => (string)x["DiseaseName"]!).ToList());
			Assert.IsTrue(listNew[2].DiseaseDefNum>0);
			Assert.IsFalse(B.DiseaseDefs.FixItemOrders());
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void DeleteInUse_IsRefusedInTheProgramsWords() {
			B.AllergyDef allergyDef=new B.AllergyDef { Description="Latex" };
			B.AllergyDefs.Insert(allergyDef);
			_kit.Rows.DictInUse[allergyDef.AllergyDefNum]=new JsonArray();
			Assert.ThrowsExactly<ApiInUseException>(() => B.AllergyDefs.Delete(allergyDef.AllergyDefNum));
			Assert.IsNotNull(_kit.Rows.Get(ApiRowTables.Get<B.AllergyDef>(),allergyDef.AllergyDefNum));
		}
		#endregion Rows

		#region Reconcile
		[TestMethod]
		public void ReconcileMedications_SendsWhatStays_AndWhatComes_AndTheNewRowsAreFilled() {
			B.MedicationPat medicationPatKept=new B.MedicationPat { MedicationPatNum=11,PatNum=5,MedicationNum=2 };
			B.MedicationPat medicationPatNew=new B.MedicationPat { PatNum=5,MedDescript="Example 10 mg",RxCui=77,DateStart=new DateTime(2026,3,4),ProvNum=9 };
			B.MedicationPat medicationPatNotTaken=new B.MedicationPat { PatNum=5,MedDescript="Other",RxCui=78 };
			_kit.Api.Serve(ApiOperations.ReconcilePatientMedications,call => new JsonObject { ["Added"]=new JsonArray(41L),["Stopped"]=new JsonArray(12L),
				["Items"]=new JsonArray(ClinicalKit.ToJson(new B.MedicationPat { MedicationPatNum=41,PatNum=5,MedicationNum=6 })) });
			HealthSaves.Reconcile(5,new List<B.MedicationPat> { medicationPatKept,medicationPatNew },new List<B.MedicationPat> { medicationPatNotTaken,medicationPatNew });
			ClinicalKit.AssertJson("{\"Keep\":[11],\"New\":[{\"DateStart\":\"2026-03-04\",\"MedDescript\":\"Example 10 mg\",\"PatNote\":\"\",\"RxCui\":77}],\"PatNum\":5,\"StopAll\":false}",
				_kit.GetBody());
			Assert.AreEqual(41,medicationPatNew.MedicationPatNum);
			Assert.AreEqual(6,medicationPatNew.MedicationNum);
			Assert.AreEqual(0,medicationPatNew.ProvNum);
			Assert.AreEqual(0,medicationPatNotTaken.MedicationPatNum);
		}

		[TestMethod]
		public void ReconcileMedications_AnEmptyList_StopsAll() {
			_kit.Api.Serve(ApiOperations.ReconcilePatientMedications,call => new JsonObject { ["Added"]=new JsonArray(),["Stopped"]=new JsonArray(),["Items"]=new JsonArray() });
			HealthSaves.Reconcile(5,new List<B.MedicationPat>(),new List<B.MedicationPat>());
			Assert.IsTrue((bool)_kit.GetBody()["StopAll"]!);
		}

		[TestMethod]
		public void ReconcileAllergies_EachWithItsDefinition_AndAnInactiveOneIsSetSo() {
			B.Allergy allergyNew=new B.Allergy { PatNum=5,Reaction="Hives",StatusIsActive=false };
			B.AllergyDef allergyDef=new B.AllergyDef { Description="Penicillin",MedicationNum=8,SnomedType=B.SnomedAllergy.DrugAllergy };
			_kit.Store(new B.Allergy { AllergyNum=51,PatNum=5,AllergyDefNum=3,Reaction="Hives",StatusIsActive=true });
			_kit.ServeRow<B.Allergy>(ApiRowTables.Get<B.Allergy>().Update!);
			_kit.Api.Serve(ApiOperations.ReconcilePatientAllergies,call => new JsonObject { ["Added"]=new JsonArray(51L),["Stopped"]=new JsonArray(),
				["Items"]=new JsonArray(_kit.Api.Documents["/allergies/51"].DeepClone()) });
			HealthSaves.Reconcile(5,new List<B.Allergy> { allergyNew },new List<B.Allergy> { allergyNew },new List<B.AllergyDef> { allergyDef });
			CollectionAssert.AreEqual(new[] { "POST /allergies/Reconcile","GET /allergies/51","PUT /allergies/51" },_kit.TakeRequests());
			Assert.IsFalse((bool)_kit.Api.Documents["/allergies/51"]["StatusIsActive"]!);
			Assert.AreEqual(3,allergyNew.AllergyDefNum);
		}

		[TestMethod]
		public void ReconcileProblems_ByTheirCode() {
			B.Disease disease=new B.Disease { PatNum=5,DateStart=new DateTime(2025,1,2),ProbStatus=B.ProblemStatus.Active };
			_kit.Api.Serve(ApiOperations.ReconcilePatientProblems,call => new JsonObject { ["Added"]=new JsonArray(61L),["Stopped"]=new JsonArray(),["Items"]=new JsonArray() });
			HealthSaves.Reconcile(5,new List<B.Disease> { new B.Disease { DiseaseNum=60,PatNum=5 },disease },new List<B.Disease> { disease },
				new List<B.DiseaseDef> { new B.DiseaseDef { DiseaseName="Asthma",SnomedCode="195967001" } });
			JsonObject body=_kit.GetBody();
			Assert.AreEqual(60,(long)body["Keep"]![0]!);
			Assert.AreEqual("195967001",(string)body["New"]![0]!["SnomedCode"]!);
			Assert.AreEqual("Active",(string)body["New"]![0]!["ProbStatus"]!);
			Assert.AreEqual(61,disease.DiseaseNum);
		}
		#endregion Reconcile

		#region An entry made as Other
		[TestMethod]
		public void ConvertAllergy_SavesTheWindowsOtherChangesFirst_ThenTheDefinition() {
			B.Allergy allergyOld=new B.Allergy { AllergyNum=5,PatNum=5,AllergyDefNum=2,Reaction="shrimps",StatusIsActive=true,SnomedReaction="" };
			_kit.Store(allergyOld);
			_kit.ServeRow<B.Allergy>(ApiRowTables.Get<B.Allergy>().Update!);
			_kit.ServeRow<B.Allergy>(ApiOperations.ConvertPatientAllergy,(call,jsonObject) => jsonObject["Reaction"]="");
			B.Allergy allergy=allergyOld.Copy();
			allergy.DateAdverseReaction=new DateTime(2020,5,6);
			HealthSaves.Convert(allergy,allergyOld,9,isTextKept:false,isMerge:false);
			CollectionAssert.AreEqual(new[] { "GET /allergies/5","PUT /allergies/5","GET /allergies/5","POST /allergies/5/Convert" },_kit.TakeRequests());
			Assert.AreEqual(9,allergy.AllergyDefNum);
			Assert.AreEqual("",allergy.Reaction);
			Assert.AreEqual("2020-05-06",(string)_kit.Api.Documents["/allergies/5"]["DateAdverseReaction"]!);
		}

		[TestMethod]
		public void ConvertProblem_ChangedElsewhere_IsRefused_AndNothingSent() {
			B.Disease diseaseOld=new B.Disease { DiseaseNum=6,PatNum=5,DiseaseDefNum=2,PatNote="sugar" };
			_kit.Store(diseaseOld);
			_kit.Api.Documents["/diseases/6"]["PatNote"]="sugar, type 2";
			_kit.ServeRow<B.Disease>(ApiOperations.ConvertPatientProblem);
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => HealthSaves.Convert(diseaseOld.Copy(),diseaseOld,9,isTextKept:true,isMerge:false));
			CollectionAssert.AreEqual(new[] { "GET /diseases/6" },_kit.TakeRequests());
		}
		#endregion An entry made as Other

		#region Medical, vital signs
		[TestMethod]
		public void SaveMedical_OnlyWhatChanged_InOneSave() {
			B.Patient patientOld=new B.Patient { PatNum=5,SmokingSnoMed="",MedUrgNote="Asthma",Premed=false };
			B.Patient patient=patientOld.Copy();
			patient.Premed=true;
			B.PatientNote patientNoteOld=new B.PatientNote { PatNum=5,Medical="Old",Service="S",MedicalComp="" };
			B.PatientNote patientNote=patientNoteOld.Copy();
			patientNote.Medical="New";
			_kit.Api.Serve(ApiOperations.SaveMedicalHistory,call => new JsonObject { ["EhrMeasureEventNum"]=null,["MedsNotRecorded"]=true });
			Assert.IsTrue(HealthSaves.SaveMedical(this,patient,patientOld,patientNote,patientNoteOld,isMedsDocumented:true));
			ClinicalKit.AssertJson("{\"Medical\":\"New\",\"MedsDocumented\":true,\"Premed\":true}",_kit.GetBody());
			CollectionAssert.AreEqual(new[] { "POST /chartmodules/5/MedicalHistory" },_kit.TakeRequests());
			Assert.IsFalse(HealthSaves.SaveMedical(this,patient,patient.Copy(),patientNote,patientNote.Copy(),isMedsDocumented:null));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void SaveVitalsign_New_AndThenWhatIsStored() {
			B.Vitalsign vitalsign=new B.Vitalsign { PatNum=5,DateTaken=new DateTime(2026,3,4),Height=70,Weight=180.5f,BpSystolic=120,BpDiastolic=80,Pulse=60,
				HeightExamCode="8302-2",WeightExamCode="29463-7" };
			_kit.Api.Serve(ApiOperations.SaveVitalsign,call => ClinicalKit.ToJson(new B.Vitalsign { VitalsignNum=71,PatNum=5,DateTaken=new DateTime(2026,3,4),Height=70,Weight=180.5f,
				BpSystolic=120,BpDiastolic=80,Pulse=60,BMIPercentile=-1,WeightCode="238131007",PregDiseaseNum=33 }),call => "");
			HealthSaves.SaveVitalsign(vitalsign,null,isPregnant:true,diseaseDefNumPreg:12,isNotPerformedKept:true);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual(12,(long)body["DiseaseDefNum"]!);
			Assert.AreEqual(180.5m,(decimal)body["Weight"]!);
			Assert.IsFalse(body.ContainsKey("VitalsignNum"));
			Assert.AreEqual(71,vitalsign.VitalsignNum);
			Assert.AreEqual("238131007",vitalsign.WeightCode);
			Assert.AreEqual(33,vitalsign.PregDiseaseNum);
		}

		[TestMethod]
		public void SaveVitalsign_ChangedElsewhere_IsRefused_AndDeleteTakesWhatWasNotPerformed() {
			B.Vitalsign vitalsign=new B.Vitalsign { VitalsignNum=72,PatNum=5,DateTaken=new DateTime(2026,3,4),Height=70,EhrNotPerformedNum=4 };
			_kit.Store(vitalsign);
			_kit.Api.Serve(ApiOperations.SaveVitalsign,call => _kit.Api.Documents["/vitalsigns/72"].DeepClone(),call => "/vitalsigns/72");
			HealthSaves.DeleteNotPerformedOf(vitalsign.Copy());
			Assert.IsFalse((bool)_kit.GetBody()["KeepNotPerformed"]!);
			_kit.Api.Documents["/vitalsigns/72"]["Height"]=71;
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => HealthSaves.SaveVitalsign(vitalsign.Copy(),vitalsign,false,0,true));
		}
		#endregion Medical, vital signs

		#region Lists
		[TestMethod]
		public void MergesAndTools_AreOneCall() {
			_kit.Api.Serve(ApiOperations.MergeAllergyDefs,call => ClinicalKit.ToJson(new B.AllergyDef { AllergyDefNum=1 }));
			B.AllergyDefs.Combine(1,2);
			ClinicalKit.AssertJson("{\"FromNums\":[2],\"IntoNum\":1}",_kit.GetBody());
			_kit.Api.Serve(ApiOperations.MergeDiseaseDefs,call => new JsonObject { ["DiseaseDefNumKept"]=1,["DiseaseNameKept"]="Asthma",["DiseaseDefNumDiscarded"]=2,
				["DiseaseNameDiscarded"]="Astma",["CountProblemsMoved"]=3,["CountPatientsWithBoth"]=1,["IsProblemsIndicateNoneMoved"]=true });
			B.DiseaseDefMergeResult diseaseDefMergeResult=B.DiseaseDefs.Merge(1,2);
			Assert.AreEqual(3,diseaseDefMergeResult.CountProblemsMoved);
			Assert.IsTrue(diseaseDefMergeResult.IsProblemsIndicateNoneMoved);
			_kit.Api.Serve(ApiOperations.MergeMedications,call => new JsonObject { ["RowsChanged"]=6 });
			Assert.AreEqual(6,B.Medications.Merge(8,9));
			ClinicalKit.AssertJson("{\"FromNum\":8,\"IntoNum\":9}",_kit.GetBody());
			_kit.Api.Serve(ApiOperations.ImportMedications,call => new JsonObject { ["Added"]=1,["Skipped"]=0 });
			Assert.AreEqual(1,HealthSaves.ImportMedications(new List<B.Medication> { new B.Medication { MedName="Brand",GenericName="Generic",RxCui=4 } }));
			_kit.Api.Serve(ApiOperations.FillDiseaseDefSnomedCodes,call => new JsonObject { ["Count"]=4 });
			Assert.AreEqual(4,HealthSaves.FillSnomedCodes());
		}

		[TestMethod]
		public void FindOrCreateMedication_ACodeNotInTheTable_IsAddedByTheRecordsName() {
			_kit.Api.Serve(ApiOperations.FindOrCreateMedication,call => throw new FakeSetupListsApi.Refusal(422,"unknown_code","The practice's RxNorm table does not have this code"));
			B.Medication medication=HealthSaves.FindOrCreateMedication(99,"Example cream");
			CollectionAssert.AreEqual(new[] { "POST /medications/FindOrCreate","POST /medications" },_kit.TakeRequests());
			Assert.IsTrue(medication.MedicationNum>0);
			Assert.AreEqual("Example cream",(string)_kit.Rows.Get(ApiRowTables.Get<B.Medication>(),medication.MedicationNum)!["MedName"]!);
		}
		#endregion Lists

		#region Imports
		private void ServeImport() {
			_kit.Api.Serve(ApiOperations.ImportHealthHistory,call => new JsonObject { ["Allergies"]=new JsonArray(),["Problems"]=new JsonArray(
				new JsonObject { ["Result"]="Added",["Key"]=81 }),["Medications"]=new JsonArray(),["VitalsignNum"]=null,["VitalsAlreadyThere"]=false,
				["Changes"]=new JsonArray("Allergy added: Latex"),["NotImported"]=new JsonArray() });
		}

		private static B.EFormField MakeField(string dbLink,string value,B.EnumEFormFieldType enumEFormFieldType=B.EnumEFormFieldType.CheckBox) {
			return new B.EFormField { DbLink=dbLink,ValueString=value,FieldType=enumEFormFieldType };
		}

		[TestMethod]
		public void EFormByItself_ChecksTypedNamesAndNone_InTheFormsOrder() {
			List<B.EFormField> listFields=new List<B.EFormField> { MakeField("allergy:Latex","X"),MakeField("allergy:Penicillin",""),MakeField("allergy:Aspirin",""),
				MakeField("allergiesOther","Latex, bee stings ,shrimp",B.EnumEFormFieldType.TextField),MakeField("problemsNone","X"),MakeField("problem:Asthma","Y") };
			ImportHealthHistoryRequest request=HealthImports.MakeEFormAuto(20,listFields,listFields,new List<B.Allergy> { new B.Allergy { AllergyNum=31,AllergyDefNum=2 } },
				new List<B.AllergyDef> { new B.AllergyDef { AllergyDefNum=2,Description="penicillin" },new B.AllergyDef { AllergyDefNum=3,Description="Aspirin" } },
				new List<B.Disease> { new B.Disease { DiseaseNum=41,DiseaseDefNum=5 },new B.Disease { DiseaseNum=42,DiseaseDefNum=6 } },
				new List<B.DiseaseDef> { new B.DiseaseDef { DiseaseDefNum=5,DiseaseName="Asthma" } },isAllergyAsOther:true,isProblemAsOther:false);
			CollectionAssert.AreEqual(new[] { "Add Latex Definition","Stop 31 ","Add bee stings Other","Add shrimp Other" },
				request.Allergies!.Select(x => x.Do+" "+(x.Name??x.AllergyNum.ToString())+" "+x.Unlisted).ToList());
			CollectionAssert.AreEqual(new[] { "Stop 41 ","Stop 42 ","Add Asthma Definition" },
				request.Problems!.Select(x => x.Do+" "+(x.Name??x.DiseaseNum.ToString())+" "+x.Unlisted).ToList());
			ServeImport();
			Assert.AreEqual("Allergy added: Latex",HealthImports.Import(new object(),5,request)!.Changes[0]);
			Assert.AreEqual("EFormAuto",(string)_kit.GetBody()["Source"]!);
			Assert.AreEqual(20,(long)_kit.GetBody()["EFormNum"]!);
			Assert.IsNull(HealthImports.Import(new object(),5,HealthImports.MakeRequest("EForm",eFormNum:20)),"Nothing to do: nothing is sent.");
		}

		[TestMethod]
		public void MessagesAndTheFileBridge_SendTheirItem() {
			ServeImport();
			HealthImports.ImportMessageAllergy(5,723);
			ClinicalKit.AssertJson("[{\"Do\":\"Add\",\"RxCui\":723}]",_kit.GetBody()["Allergies"]);
			HealthImports.ImportMessageMedication(5,724);
			ClinicalKit.AssertJson("[{\"Do\":\"Add\",\"RxCui\":724}]",_kit.GetBody()["Medications"]);
			Assert.AreEqual("Added",HealthImports.ImportMessageProblem(5,"195967001",new DateTime(2025,1,2),DateTime.MinValue,"1.2.3","P-1"));
			ClinicalKit.AssertJson("[{\"DateStart\":\"2025-01-02\",\"Do\":\"SetFromMessage\",\"ExternalId\":\"P-1\",\"ExternalRoot\":\"1.2.3\",\"SnomedCode\":\"195967001\"}]",
				_kit.GetBody()["Problems"]);
			HealthImports.ImportBridgeProblem(5,7,null,"since 2020");
			ClinicalKit.AssertJson("[{\"DiseaseDefNum\":7,\"Do\":\"Add\",\"Text\":\"since 2020\"}]",_kit.GetBody()["Problems"]);
			HealthImports.ImportBridgeProblem(5,7,new B.Disease { DiseaseNum=90 },"old  new");
			ClinicalKit.AssertJson("[{\"DiseaseNum\":90,\"Do\":\"SetNote\",\"Text\":\"old  new\"}]",_kit.GetBody()["Problems"]);
		}

		[TestMethod]
		public void VitalsOfAnEForm_AreAddedOnce_InTheApisWords() {
			_kit.Api.Serve(ApiOperations.ImportHealthHistory,call => new JsonObject { ["Allergies"]=new JsonArray(),["Problems"]=new JsonArray(),["Medications"]=new JsonArray(),
				["VitalsignNum"]=91,["VitalsAlreadyThere"]=false,["Changes"]=new JsonArray("Vital signs added from eForm #20 (Example), taken 3/4/2026: Pulse 60"),
				["NotImported"]=new JsonArray() });
			B.EFormVitalImportResult result=HealthImports.ImportVitals(5,new B.Vitalsign { PatNum=5,DateTaken=new DateTime(2026,3,4),Pulse=60 },20);
			ClinicalKit.AssertJson("{\"DateTaken\":\"2026-03-04\",\"Pulse\":60}",_kit.GetBody()["Vitals"]);
			Assert.AreEqual(91,result.VitalsignNum);
			Assert.AreEqual("Vital signs added from eForm #20 (Example), taken 3/4/2026: Pulse 60",result.Description);
		}
		#endregion Imports

		#region Off, and what would write beside the API
		[TestMethod]
		public void TheAreaOff_TheDirectCodeRuns_AndTheApiIsNotCalled() {
			ApiRouting.FuncIsRoutedOverride=x => false;
			foreach(Action action in new Action[] { () => B.Allergies.Insert(new B.Allergy()),() => B.Diseases.Delete(new B.Disease { DiseaseNum=1 }),
				() => B.Medications.Merge(1,2),() => B.Vitalsigns.Delete(1) })
			{
				Exception? exception=null;
				try {
					action();
				}
				catch(Exception ex) {
					exception=ex;
				}
				Assert.IsNotNull(exception,"It waits for a database that is not there.");
				Assert.IsFalse(exception is ApiException || exception.InnerException is ApiException);
			}
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void Writers_ThatWouldWriteBesideTheApi_Stop() {
			Action[] arrayWriters=new Action[] { () => B.Allergies.ResetTimeStamps(5),() => B.Diseases.ResetTimeStamps(5),() => B.MedicationPats.ResetTimeStamps(5,true),
				() => B.MedicationPats.UpdateRxCuiForMedication(1,2),() => B.Vitalsigns.Insert(new B.Vitalsign()),() => B.Vitalsigns.Update(new B.Vitalsign()),
				() => B.Medications.InsertMany(new List<B.Medication>()),() => B.MedicationPats.InsertOrUpdateMedOrderForRx(new B.RxPat(),0,false),
				() => B.ErxLogs.Insert(new B.ErxLog()),() => B.PerioExams.Insert(new B.PerioExam()),() => B.PerioMeasures.Insert(new B.PerioMeasure()),
				() => B.PerioMeasures.InsertMany(new List<B.PerioMeasure>()),() => B.OrthoChartRows.Insert(new B.OrthoChartRow()),
				() => B.OrthoCharts.Insert(new B.OrthoChart()),() => B.OrthoChartTabLinks.Sync(new List<B.OrthoChartTabLink>(),new List<B.OrthoChartTabLink>()) };
			foreach(Action action in arrayWriters) {
				Assert.ThrowsExactly<InvalidOperationException>(action);
			}
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}
		#endregion Off, and what would write beside the API
	}
}
