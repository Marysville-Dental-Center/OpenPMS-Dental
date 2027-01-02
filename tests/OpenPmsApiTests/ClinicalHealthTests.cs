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
			Walk(new B.MedicalOrder { PatNum=5,ProvNum=2,Description="Lipids",DateTimeOrder=new DateTime(2026,3,4,9,30,0) },B.MedicalOrders.Insert,x => x.Description+="s",
				(x,y) => HealthSaves.SaveRow(x,y,isNew:false),x => B.MedicalOrders.Delete(x.MedicalOrderNum),"Description");
			Walk(new B.LabPanel { PatNum=5,ServiceName="Lipid Panel" },B.LabPanels.Insert,x => x.MedicalOrderNum++,(x,y) => HealthSaves.SaveRow(x,y,isNew:false),
				x => B.LabPanels.Delete(x.LabPanelNum),"MedicalOrderNum");
			Walk(new B.LabResult { LabPanelNum=5,TestName="Cholesterol",DateTimeTest=new DateTime(2026,3,4,9,30,0) },B.LabResults.Insert,x => x.ObsValue+="1",
				(x,y) => HealthSaves.SaveRow(x,y,isNew:false),x => B.LabResults.Delete(x.LabResultNum),"ObsValue");
		}

		[TestMethod]
		public void SaveRow_NothingChanged_SendsNothing_AndSaysSo() {
			B.Allergy allergy=new B.Allergy { PatNum=5,AllergyDefNum=3 };
			Assert.IsTrue(HealthSaves.SaveRow(allergy,allergy.Copy(),isNew:true));
			_kit.TakeRequests();
			Assert.IsFalse(HealthSaves.SaveRow(allergy,allergy.Copy(),isNew:false));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			//The windows of an allergy, a problem, a medication and the family's health: no line of what nobody changed. It would go to the database.
			using(DataConnectionBase.DatabaseGuard.Scope scope=DataConnectionBase.DatabaseGuard.On()) {
				Assert.IsTrue(OpenPmsDental.ClinicalL.TrySaveRow(allergy,allergy.Copy(),isNew:false));
				CollectionAssert.AreEqual(new string[0],scope.Refusals);
			}
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			string source=ApiAreaTests.ReadSource("OpenPmsDentalBusiness","Data Interface","EhrProvKeys.cs");
			int index=source.LastIndexOf("if(ClinicalCalls.IsRouted()) {",source.IndexOf("HealthSaves.SaveRow(ehrProvKey,",StringComparison.Ordinal),StringComparison.Ordinal);//the window's save
			string routed=source.Substring(index,source.IndexOf("return \"\";",index,StringComparison.Ordinal)-index);
			StringAssert.Contains(routed,"HealthSaves.SaveRow(ehrProvKey,","in the same block, before its return");
			Assert.IsFalse(routed.Contains("MakeLogEntry"));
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
			HealthSaves.Reconcile(5,new List<B.MedicationPat> { medicationPatKept,medicationPatNew },new List<B.MedicationPat> { medicationPatKept },
				() => new List<B.MedicationPat> { medicationPatKept },new List<B.MedicationPat> { medicationPatNotTaken,medicationPatNew });
			ClinicalKit.AssertJson("{\"Keep\":[11],\"Known\":[11],\"New\":[{\"DateStart\":\"2026-03-04\",\"MedDescript\":\"Example 10 mg\",\"PatNote\":\"\",\"RxCui\":77}],\"PatNum\":5,\"StopAll\":false}",
				_kit.GetBody());
			Assert.AreEqual(41,medicationPatNew.MedicationPatNum);
			Assert.AreEqual(6,medicationPatNew.MedicationNum);
			Assert.AreEqual(0,medicationPatNew.ProvNum);
			Assert.AreEqual(0,medicationPatNotTaken.MedicationPatNum);
		}

		[TestMethod]
		public void ReconcileMedications_AnEmptyList_StopsAll() {
			_kit.Api.Serve(ApiOperations.ReconcilePatientMedications,call => new JsonObject { ["Added"]=new JsonArray(),["Stopped"]=new JsonArray(),["Items"]=new JsonArray() });
			HealthSaves.Reconcile(5,new List<B.MedicationPat>(),new List<B.MedicationPat>(),() => new List<B.MedicationPat>(),new List<B.MedicationPat>());
			Assert.IsTrue((bool)_kit.GetBody()["StopAll"]!);
		}

		[TestMethod]
		public void ReconcileAllergies_EachWithItsDefinition_AndAnInactiveOneAsItIs() {
			B.Allergy allergyActive=new B.Allergy { PatNum=5,Reaction="Hives",StatusIsActive=true };
			B.Allergy allergyInactive=new B.Allergy { PatNum=5,Reaction="",StatusIsActive=false };
			_kit.Store(new B.Allergy { AllergyNum=51,PatNum=5,AllergyDefNum=3,Reaction="Hives",StatusIsActive=true });
			_kit.Store(new B.Allergy { AllergyNum=52,PatNum=5,AllergyDefNum=4,Reaction="",StatusIsActive=false });
			_kit.Api.Serve(ApiOperations.ReconcilePatientAllergies,call => new JsonObject { ["Added"]=new JsonArray(51L,52L),["Stopped"]=new JsonArray(),
				["Items"]=new JsonArray(_kit.Api.Documents["/allergies/51"].DeepClone()) });
			List<B.Allergy> listNew=new List<B.Allergy> { allergyActive,allergyInactive };
			HealthSaves.Reconcile(5,listNew,new List<B.Allergy>(),() => new List<B.Allergy>(),listNew,new List<B.AllergyDef> { new B.AllergyDef { Description="Penicillin",MedicationNum=8 },new B.AllergyDef { Description="Latex" } });
			CollectionAssert.AreEqual(new[] { true,false },_kit.GetBody()["New"]!.AsArray().Select(x => (bool)x!["StatusIsActive"]!).ToList());
			CollectionAssert.AreEqual(new[] { "POST /allergies/Reconcile","GET /allergies/52" },_kit.TakeRequests(),"One save.");
			Assert.AreEqual("51 3, 52 4",string.Join(", ",listNew.Select(x => x.AllergyNum+" "+x.AllergyDefNum)));
		}

		///<summary>The UNII goes with the definition, in capitals; what is no UNII is left out, never an empty text.</summary>
		[TestMethod]
		public void ReconcileAllergies_WithTheirUnii() {
			string[] arrayUniis=new[] { "TESTUNII09","testunii08","","TESTUNII0","TESTUNII-9",null! };
			for(int i=0;i<arrayUniis.Length;i++) {
				_kit.Store(new B.Allergy { AllergyNum=71+i,PatNum=5,AllergyDefNum=3,Reaction="",StatusIsActive=true });
			}
			_kit.Api.Serve(ApiOperations.ReconcilePatientAllergies,call => new JsonObject { ["Added"]=new JsonArray(arrayUniis.Select((x,i) => (JsonNode)(71L+i)).ToArray()),["Stopped"]=new JsonArray(),
				["Items"]=new JsonArray(arrayUniis.Select((x,i) => _kit.Api.Documents["/allergies/"+(71+i)].DeepClone()).ToArray()) });
			List<B.Allergy> listNew=arrayUniis.Select(x => new B.Allergy { PatNum=5,Reaction="",StatusIsActive=true }).ToList();
			HealthSaves.Reconcile(5,listNew,new List<B.Allergy>(),() => new List<B.Allergy>(),listNew,arrayUniis.Select((x,i) => new B.AllergyDef { Description="Example "+i,UniiCode=x }).ToList());
			CollectionAssert.AreEqual(new[] { "TESTUNII09","TESTUNII08",null,null,null,null },_kit.GetBody()["New"]!.AsArray().Select(x => (string?)x!["UniiCode"]).ToList());
		}

		[TestMethod]
		public void ReconcileProblems_ByTheirCode() {
			B.Disease disease=new B.Disease { PatNum=5,DateStart=new DateTime(2025,1,2),ProbStatus=B.ProblemStatus.Active };
			_kit.Api.Serve(ApiOperations.ReconcilePatientProblems,call => new JsonObject { ["Added"]=new JsonArray(61L),["Stopped"]=new JsonArray(),["Items"]=new JsonArray() });
			HealthSaves.Reconcile(5,new List<B.Disease> { new B.Disease { DiseaseNum=60,PatNum=5 },disease },new List<B.Disease> { new B.Disease { DiseaseNum=60 } },
				() => new List<B.Disease> { new B.Disease { DiseaseNum=60 } },new List<B.Disease> { disease },
				new List<B.DiseaseDef> { new B.DiseaseDef { DiseaseName="Asthma",SnomedCode="195967001" } });
			JsonObject body=_kit.GetBody();
			Assert.AreEqual(60,(long)body["Keep"]![0]!);
			Assert.AreEqual("195967001",(string)body["New"]![0]!["SnomedCode"]!);
			Assert.AreEqual("Active",(string)body["New"]![0]!["ProbStatus"]!);
			Assert.AreEqual(61,disease.DiseaseNum);
		}

		///<summary>Two computers on one patient: an entry added while the window was open was made inactive without a word, and so was a medication that stops today, which the window does not show. One that is not
		///active any more can't be kept.</summary>
		[TestMethod]
		public void ReconcileMedications_WhatTheWindowNeverShowed_Stays() {
			B.MedicationPat Pat(long num) => new B.MedicationPat { MedicationPatNum=num,PatNum=5 };
			_kit.Api.Serve(ApiOperations.ReconcilePatientMedications,call => new JsonObject { ["Added"]=new JsonArray(),["Stopped"]=new JsonArray(),["Items"]=new JsonArray() });
			//Shown: 11 to 13. The user keeps 11 and 12; 12 was stopped on another computer, and 14 was added there.
			HealthSaves.Reconcile(5,new List<B.MedicationPat> { Pat(11),Pat(12) },new List<B.MedicationPat> { Pat(11),Pat(12),Pat(13) },() => new List<B.MedicationPat> { Pat(11),Pat(13),Pat(14) },
				new List<B.MedicationPat>());
			ClinicalKit.AssertJson("[11,14]",_kit.GetBody()["Keep"]);
			ClinicalKit.AssertJson("[11,12,13]",_kit.GetBody()["Known"]);
			//Everything that was shown is taken away; what was not stays.
			HealthSaves.Reconcile(5,new List<B.MedicationPat>(),new List<B.MedicationPat> { Pat(11) },() => new List<B.MedicationPat> { Pat(11),Pat(14) },new List<B.MedicationPat>());
			ClinicalKit.AssertJson("[14]",_kit.GetBody()["Keep"]);
			Assert.IsTrue((bool)_kit.GetBody()["StopAll"]!);
		}

		///<summary>A row that came in between the reading and the save: read and sent once more, with a new key and without a question. A second time in a row it is said.</summary>
		[TestMethod]
		public void ReconcileMedications_ChangedInBetween_IsReadAndSentOnceMore() {
			B.MedicationPat Pat(long num) => new B.MedicationPat { MedicationPatNum=num,PatNum=5 };
			int countRefusals=1;
			_kit.Api.Serve(ApiOperations.ReconcilePatientMedications,call => countRefusals-->0 ? throw new FakeSetupListsApi.Refusal(409,"list_changed","The list changed meanwhile")
				: new JsonObject { ["Added"]=new JsonArray(),["Stopped"]=new JsonArray(),["Items"]=new JsonArray() });
			int countReads=0;
			void Save() => HealthSaves.Reconcile(5,new List<B.MedicationPat> { Pat(11) },new List<B.MedicationPat> { Pat(11) },
				() => countReads++==0 ? new List<B.MedicationPat> { Pat(11) } : new List<B.MedicationPat> { Pat(11),Pat(14) },new List<B.MedicationPat>());
			Save();
			ClinicalKit.AssertJson("[11,14]",_kit.GetBody()["Keep"]);
			Assert.AreEqual(2,_kit.Server.GetRequests().Select(x => x.GetHeader("Idempotency-Key")).Distinct().Count());
			countRefusals=2;
			countReads=0;
			Assert.AreEqual("list_changed",Assert.ThrowsExactly<ApiException>(Save).Code);
			Assert.AreEqual(2,countReads);
		}

		///<summary>No answer came, although the save was done: what it added is active now, but it is the same save, not one with more to keep and the new entry once more.</summary>
		[TestMethod]
		public void ReconcileMedications_ALostAnswer_AddsNothingTwice() {
			B.MedicationPat medicationPatNew=new B.MedicationPat { PatNum=5,MedDescript="Example \uD83D\uDE00",RxCui=77 };
			List<B.MedicationPat> listReconciled=new List<B.MedicationPat> { medicationPatNew };
			_kit.Api.Serve(ApiOperations.ReconcilePatientMedications,call => new JsonObject { ["Added"]=new JsonArray(41L),["Stopped"]=new JsonArray(),["Items"]=new JsonArray() });
			List<B.MedicationPat> listActive=new List<B.MedicationPat>();
			void Save() => HealthSaves.Reconcile(5,listReconciled,new List<B.MedicationPat>(),() => listActive,new List<B.MedicationPat> { medicationPatNew });
			_kit.Api.CountAnswersToLose=10;
			Assert.Throws<ApiException>(Save);
			_kit.Api.CountAnswersToLose=0;
			listActive.Add(new B.MedicationPat { MedicationPatNum=41,PatNum=5 });
			Save();
			Assert.AreEqual(1,_kit.Server.GetRequests().Select(x => x.GetHeader("Idempotency-Key")+x.Body).Distinct().Count());
			Assert.AreEqual(41,medicationPatNew.MedicationPatNum);
		}
		#endregion Reconcile

		#region An entry made as Other
		[TestMethod]
		public void ConvertAllergy_WithTheWindowsOtherChanges_InOneSave() {
			B.Allergy allergyOld=new B.Allergy { AllergyNum=5,PatNum=5,AllergyDefNum=2,Reaction="shrimps",StatusIsActive=true,SnomedReaction="",
				DateAdverseReaction=new DateTime(2020,5,6) };
			_kit.Store(allergyOld);
			_kit.ServeRow<B.Allergy>(ApiOperations.ConvertPatientAllergy,(call,jsonObject) => jsonObject["Reaction"]="");
			B.Allergy allergy=allergyOld.Copy();
			allergy.DateAdverseReaction=DateTime.MinValue;
			allergy.SnomedReaction="247472004";
			allergy.Reaction="shrimps and crab";
			HealthSaves.Convert(allergy,allergyOld,9,isTextKept:false,isMerge:false);
			ClinicalKit.AssertJson("{\"AllergyDefNum\":9,\"KeepText\":false,\"Merge\":false,\"SnomedReaction\":\"247472004\",\"DateAdverseReaction\":null}",_kit.GetBody());
			CollectionAssert.AreEqual(new[] { "GET /allergies/5","POST /allergies/5/Convert" },_kit.TakeRequests());
			Assert.AreEqual("9  247472004",allergy.AllergyDefNum+" "+allergy.Reaction+" "+allergy.SnomedReaction);
			Assert.IsTrue(allergy.DateAdverseReaction.Year<1880);
		}

		[TestMethod]
		public void ConvertProblem_SendsWhatChanged_TheTextWhenItIsKept() {
			B.Disease diseaseOld=new B.Disease { DiseaseNum=6,PatNum=5,DiseaseDefNum=2,PatNote="sugar",SnomedProblemType="",ProbStatus=B.ProblemStatus.Active };
			_kit.Store(diseaseOld);
			_kit.ServeRow<B.Disease>(ApiOperations.ConvertPatientProblem);
			B.Disease disease=diseaseOld.Copy();
			disease.PatNote="sugar, type 2";
			disease.DateStart=new DateTime(2024,2,3);
			disease.ProbStatus=B.ProblemStatus.Resolved;
			HealthSaves.Convert(disease,diseaseOld,9,isTextKept:true,isMerge:false);
			ClinicalKit.AssertJson("{\"DiseaseDefNum\":9,\"KeepText\":true,\"Merge\":false,\"PatNote\":\"sugar, type 2\",\"ProbStatus\":\"Resolved\",\"DateStart\":\"2024-02-03\"}",_kit.GetBody());
			Assert.AreEqual(9,disease.DiseaseDefNum);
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
			_kit.Store(patientNoteOld);
			Assert.IsTrue(HealthSaves.SaveMedical(this,patient,patientOld,patientNote,patientNoteOld,isMedsDocumented:true));
			ClinicalKit.AssertJson("{\"Medical\":\"New\",\"MedsDocumented\":true,\"Premed\":true}",_kit.GetBody());
			CollectionAssert.AreEqual(new[] { "GET /patientnotes/5","POST /chartmodules/5/MedicalHistory" },_kit.TakeRequests(),"what is stored of the note, and the save");
			Assert.IsFalse(HealthSaves.SaveMedical(this,patient,patient.Copy(),patientNote,patientNote.Copy(),isMedsDocumented:null));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			//As the program's own save stores them: one kind of line end, and no sign that the database can't hold.
			patientNoteOld.Medical="One\r\nTwo";
			patientNote.Medical="One\nTwo";
			Assert.IsFalse(HealthSaves.SaveMedical(this,patient,patient.Copy(),patientNote,patientNoteOld,isMedsDocumented:null));
			Assert.AreEqual(0,_kit.TakeRequests().Count,"the box's line ends are no change");
			_kit.Store(patientNoteOld);
			patientNote.Medical="One\nTwo \u2714 \uD83D\uDE00";
			HealthSaves.SaveMedical(this,patient,patient.Copy(),patientNote,patientNoteOld,isMedsDocumented:null);
			Assert.AreEqual("One\r\nTwo \u2714 \uFFFD",(string)_kit.GetBody()["Medical"]!);
		}

		///<summary>Two people write in the same note: the later save asks, and doesn't replace the other's text by itself.</summary>
		[TestMethod]
		public void SaveMedical_ANoteThatSomebodyElseChanged_IsNotReplacedUnasked() {
			B.Patient patientOld=new B.Patient { PatNum=5,SmokingSnoMed="",MedUrgNote="Asthma" };
			B.Patient patient=patientOld.Copy();
			B.PatientNote patientNoteOld=new B.PatientNote { PatNum=5,Medical="Old",Service="S",MedicalComp="" };
			B.PatientNote patientNote=patientNoteOld.Copy();
			_kit.Api.Serve(ApiOperations.SaveMedicalHistory,call => new JsonObject { ["EhrMeasureEventNum"]=null,["MedsNotRecorded"]=false });
			_kit.Store(patientNoteOld);
			_kit.Store(patientOld);
			JsonObject jsonObjectNote=_kit.Api.Documents["/patientnotes/5"];
			JsonObject jsonObjectPatient=_kit.Api.Documents["/patients/5"];
			//Another note than the one changed here: nothing is asked, and it isn't sent
			jsonObjectNote["Service"]="Of somebody else";
			patientNote.Medical="Mine";
			HealthSaves.SaveMedical(this,patient,patientOld,patientNote,patientNoteOld,isMedsDocumented:null);
			ClinicalKit.AssertJson("{\"Medical\":\"Mine\"}",_kit.GetBody());
			_kit.TakeRequests();
			//The same note, and the one of the patient's row
			jsonObjectNote["Medical"]="Of somebody else";
			jsonObjectPatient["MedUrgNote"]="Urgent of somebody else";
			patient.MedUrgNote="Asthma, mine";
			ApiFieldsChangedException ex=Assert.ThrowsExactly<ApiFieldsChangedException>(() => HealthSaves.SaveMedical(this,patient,patientOld,patientNote,patientNoteOld,isMedsDocumented:null));
			CollectionAssert.AreEqual(new[] { "MedUrgNote: Urgent of somebody else","Medical: Of somebody else" },ex.Stored.Select(x => x.Key+": "+(string?)x.Value).ToArray());
			CollectionAssert.AreEqual(new[] { "GET /patients/5","GET /patientnotes/5" },_kit.TakeRequests(),"nothing is saved");
			//Yes: over what was shown
			ex.Accept();
			HealthSaves.SaveMedical(this,patient,patientOld,patientNote,patientNoteOld,isMedsDocumented:null);
			ClinicalKit.AssertJson("{\"Medical\":\"Mine\",\"MedUrgNote\":\"Asthma, mine\"}",_kit.GetBody());
			_kit.TakeRequests();
			//Somebody else wrote the same
			jsonObjectNote["Medical"]="Same";
			jsonObjectPatient["MedUrgNote"]="Asthma, mine";
			patientNote.Medical="Same";
			HealthSaves.SaveMedical(this,patient,patientOld,patientNote,patientNoteOld,isMedsDocumented:null);
			Assert.AreEqual(1,_kit.TakeRequests().Count(x => x.StartsWith("POST ",StringComparison.Ordinal)));
			//The smoking status
			jsonObjectPatient["SmokingSnoMed"]="8517006";
			patient.SmokingSnoMed="266919005";
			ex=Assert.ThrowsExactly<ApiFieldsChangedException>(() => HealthSaves.SaveMedical(this,patient,patientOld,patientNoteOld,patientNoteOld,isMedsDocumented:null));
			Assert.AreEqual("SmokingSnoMed: 8517006",string.Join(", ",ex.Stored.Select(x => x.Key+": "+x.Value)));
			Assert.AreEqual(0,_kit.TakeRequests().Count(x => x.StartsWith("POST ",StringComparison.Ordinal)));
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
		public void SaveVitalsign_ChangedElsewhere_IsRefused_AndDeleteTakesOnlyWhatWasNotPerformed() {
			B.Vitalsign vitalsign=new B.Vitalsign { VitalsignNum=72,PatNum=5,DateTaken=new DateTime(2026,3,4),Height=70,EhrNotPerformedNum=4 };
			_kit.Store(vitalsign);
			_kit.Api.Serve(ApiOperations.SaveVitalsign,call => _kit.Api.Documents["/vitalsigns/72"].DeepClone(),call => "/vitalsigns/72");
			_kit.Api.Documents["/ehrnotperformeds/4"]=new JsonObject { ["EhrNotPerformedNum"]=4 };
			_kit.Api.Serve(ApiOperations.DeleteEhrNotPerformed,call => null,call => "/ehrnotperformeds/4");
			B.EhrNotPerformeds.Delete(4);
			CollectionAssert.AreEqual(new[] { "GET /ehrnotperformeds/4","DELETE /ehrnotperformeds/4" },_kit.TakeRequests(),"The exam is not saved again.");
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

		///<summary>Both records as the window showed them go along, and a merge of one that somebody has changed since is not made. Server 1.0.0, which does not compare, gets the request as before.</summary>
		[TestMethod]
		public void AMerge_SaysWhatWasShown_WhereTheServerCompares() {
			_kit.Api.Serve(ApiOperations.MergeMedications,call => new JsonObject { ["RowsChanged"]=6 });
			B.Medication medicationFrom=new B.Medication { MedName="Example",RxCui=12 };
			B.Medication medicationInto=new B.Medication { MedName="Example 2",RxCui=13 };
			B.Medications.Insert(medicationFrom);
			B.Medications.Insert(medicationInto);
			string from="/medications/"+medicationFrom.MedicationNum;
			string into="/medications/"+medicationInto.MedicationNum;
			void Merge(ShownRecords? shownRecords) {
				_kit.TakeRequests();
				using IDisposable? shown=shownRecords?.Begin();
				B.Medications.Merge(medicationFrom.MedicationNum,medicationInto.MedicationNum);
			}
			try {
				ChangedWhole.FuncIsAsReadComparedOverride=() => false;
				Merge(ShownRecords.Of(medicationFrom,medicationInto));
				Assert.IsFalse(_kit.GetBody().ContainsKey("ETags"));
				CollectionAssert.AreEqual(new[] { "POST /medications/Merge" },_kit.TakeRequests());
				ChangedWhole.FuncIsAsReadComparedOverride=() => true;
				Merge(null);
				Assert.IsFalse(_kit.GetBody().ContainsKey("ETags"),"A caller that showed nothing has nothing to say.");
				Merge(ShownRecords.Of(medicationFrom,medicationInto));
				CollectionAssert.AreEquivalent(new[] { medicationFrom.MedicationNum.ToString(),medicationInto.MedicationNum.ToString() },_kit.GetBody()["ETags"]!.AsObject().Select(x => x.Key).ToArray());
				CollectionAssert.AreEqual(new[] { "GET "+from,"GET "+into,"POST /medications/Merge" },_kit.TakeRequests());
				Merge(ShownRecords.ReadNow<B.Medication>(medicationFrom.MedicationNum));
				Assert.AreEqual(1,_kit.GetBody()["ETags"]!.AsObject().Count,"The version that was read before the question.");
				_kit.Rows.ChangeElsewhere(ApiRowTables.Get<B.Medication>(),medicationInto.MedicationNum,"MedName","Another one");
				Assert.ThrowsExactly<ApiPreconditionFailedException>(() => Merge(ShownRecords.Of(medicationFrom,medicationInto)));
				Assert.IsFalse(_kit.TakeRequests().Any(x => x.StartsWith("POST")),"Nothing was merged.");
				Merge(ShownRecords.Of(medicationFrom,new B.Medication { MedicationNum=990 }));
				Assert.AreEqual(1,_kit.GetBody()["ETags"]!.AsObject().Count,"Only what was shown.");
			}
			finally {
				ChangedWhole.FuncIsAsReadComparedOverride=null;
			}
		}

		[TestMethod]
		public void FindOrCreateMedication_ByTheRecordsName_OrTheTables() {
			_kit.Api.Serve(ApiOperations.FindOrCreateMedication,call => ClinicalKit.ToJson(new B.Medication { MedicationNum=61,MedName="Example cream",RxCui=99,GenericNum=61 }));
			Assert.AreEqual(61,HealthSaves.FindOrCreateMedication(99,"Example cream").MedicationNum);
			ClinicalKit.AssertJson("{\"RxCui\":99,\"Name\":\"Example cream\"}",_kit.GetBody());
			HealthSaves.FindOrCreateMedication(99);
			ClinicalKit.AssertJson("{\"RxCui\":99}",_kit.GetBody());
			CollectionAssert.AreEqual(new[] { "POST /medications/FindOrCreate","POST /medications/FindOrCreate" },_kit.TakeRequests());
		}

		///<summary>Bug 94: findOrCreateMedication takes no name without a code, so a medication that a received record names without one is added as in the list's window. Who may not do that
		///keeps the allergy by its name.</summary>
		[TestMethod]
		public void AReceivedMedication_WithoutACode_IsAddedByItsName_OrTheAllergyGoesWithoutIt() {
			Assert.IsNull(B.Medications.GetMedicationFromDbByRxCui(0),"The database (there is none here) is not asked.");
			Assert.IsNull(B.Medications.FindOrMakeForRecord(0," "),"Neither a code nor a name.");
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			B.Medication medication=B.Medications.MakeForRecord(0,"Example cream");
			Assert.AreEqual("Example cream 0",(string)_kit.GetBody()["MedName"]!+" "+medication.RxCui);
			CollectionAssert.AreEqual(new[] { "POST /medications" },_kit.TakeRequests(),"One save: the API makes it its own generic.");
			Assert.AreNotEqual(0,medication.MedicationNum);
			Assert.AreEqual(medication.MedicationNum,medication.GenericNum);
			_kit.Api.Serve(ApiOperations.FindOrCreateMedication,call => ClinicalKit.ToJson(new B.Medication { MedicationNum=61,MedName="Example gel",RxCui=99,GenericNum=61 }));
			Assert.AreEqual(61,B.Medications.MakeForRecord(99,"Example gel").MedicationNum);
			CollectionAssert.AreEqual(new[] { "POST /medications/FindOrCreate" },_kit.TakeRequests());
			_kit.Api.Serve(ApiRowTables.Get<B.Medication>().Create!,call => throw new FakeSetupListsApi.Refusal(403,"not_granted","Not granted",x => x["Permissions"]=new JsonArray("MedicationDefEdit")));
			Assert.IsNull(B.Medications.MakeForRecord(0,"Example lotion"));
			//The allergy of it: by its name alone.
			B.Allergy allergy=new B.Allergy { PatNum=5,Reaction="Hives",SnomedReaction="",StatusIsActive=true };
			_kit.Store(new B.Allergy { AllergyNum=53,PatNum=5,AllergyDefNum=6,Reaction="Hives",StatusIsActive=true });
			_kit.Api.Serve(ApiOperations.ReconcilePatientAllergies,call => new JsonObject { ["Added"]=new JsonArray(53L),["Stopped"]=new JsonArray(),
				["Items"]=new JsonArray(_kit.Api.Documents["/allergies/53"].DeepClone()) });
			List<B.Allergy> listNew=new List<B.Allergy> { allergy };
			HealthSaves.Reconcile(5,listNew,new List<B.Allergy>(),() => new List<B.Allergy>(),listNew,new List<B.AllergyDef> { new B.AllergyDef { Description="Example lotion" } });
			JsonNode jsonNode=_kit.GetBody()["New"]![0]!;
			Assert.AreEqual("Example lotion",(string)jsonNode["Description"]!);
			Assert.IsNull(jsonNode["MedicationNum"]);
			Assert.AreEqual(6,allergy.AllergyDefNum);
		}

		///<summary>As the program (SheetImportHealth): found by the name; without one it goes in as Other, or is made where staff ticked that; the API sets an inactive row active because the source is a sheet.</summary>
		[TestMethod]
		public void AYesOnASheet_GoesByItsName() {
			ServeImport();
			ImportHealthHistoryRequest request=HealthImports.MakeRequest("Sheet",sheetNum:12);
			request.Allergies!.Add(HealthImports.MakeSheetAllergy("Latex",isAddedToList:true));
			request.Problems!.Add(HealthImports.MakeSheetProblem("Asthma",isAddedToList:false));
			HealthImports.Import(new object(),5,request);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("Sheet 12",body["Source"]+" "+body["SheetNum"]);
			ClinicalKit.AssertJson("[{\"Do\":\"Add\",\"Name\":\"Latex\",\"Unlisted\":\"Definition\"}]",body["Allergies"]);
			ClinicalKit.AssertJson("[{\"Do\":\"Add\",\"Name\":\"Asthma\",\"Unlisted\":\"Other\"}]",body["Problems"]);
		}

		///<summary>A No stops nothing by itself: nothing is sent for it (owner, 2027-01-01).</summary>
		[TestMethod]
		public void EFormByItself_ANoStopsNothing() {
			ImportHealthHistoryRequest request=HealthImports.MakeEFormAuto(3,new List<B.EFormField> { MakeField("allergy:Latex ","N",B.EnumEFormFieldType.RadioButtons) },
				new List<B.EFormField>(),new List<B.Allergy> { new B.Allergy { AllergyNum=71,AllergyDefNum=1 },new B.Allergy { AllergyNum=72,AllergyDefNum=2 } },
				new[] { new B.AllergyDef { AllergyDefNum=1,Description="LATEX",IsHidden=true },new B.AllergyDef { AllergyDefNum=2,Description="latex" } }.OrderBy(x => x.IsHidden).ToList(),
				new List<B.Disease>(),new List<B.DiseaseDef>(),true,true);
			Assert.AreEqual(0,request.Allergies!.Count);
		}

		///<summary>What the patient confirms is not added a second time: under a hidden definition of the name, checked or typed, or as the text of an "Other" (bug 115).</summary>
		[TestMethod]
		public void EFormByItself_WhatThePatientHasUnderAHiddenDefinition_IsNotAdded() {
			List<B.EFormField> listFields=new List<B.EFormField> { MakeField("allergy:Latex","X"),MakeField("allergiesOther","penicillin, kiwi, shrimp",B.EnumEFormFieldType.TextField),
				MakeField("problem:Asthma","Y"),MakeField("problemsOther","gout",B.EnumEFormFieldType.TextField) };
			ImportHealthHistoryRequest request=HealthImports.MakeEFormAuto(3,listFields,listFields,new List<B.Allergy> { new B.Allergy { AllergyNum=71,AllergyDefNum=1 },
					new B.Allergy { AllergyNum=72,AllergyDefNum=3 },new B.Allergy { AllergyNum=73,AllergyDefNum=4,Reaction="Kiwi" } },
				new List<B.AllergyDef> { new B.AllergyDef { AllergyDefNum=2,Description="Latex" },new B.AllergyDef { AllergyDefNum=5,Description="Other" },
					new B.AllergyDef { AllergyDefNum=1,Description="Latex",IsHidden=true },new B.AllergyDef { AllergyDefNum=3,Description="Penicillin",IsHidden=true },
					new B.AllergyDef { AllergyDefNum=4,Description="Other",IsHidden=true } },
				new List<B.Disease> { new B.Disease { DiseaseNum=81,DiseaseDefNum=1 },new B.Disease { DiseaseNum=82,DiseaseDefNum=2 } },
				new List<B.DiseaseDef> { new B.DiseaseDef { DiseaseDefNum=3,DiseaseName="Asthma" },new B.DiseaseDef { DiseaseDefNum=1,DiseaseName="Asthma",IsHidden=true },
					new B.DiseaseDef { DiseaseDefNum=2,DiseaseName="Gout",IsHidden=true } },true,true);
			Assert.AreEqual("Add shrimp",request.Allergies!.Select(x => x.Do+" "+x.Name).Single());
			Assert.AreEqual(0,request.Problems!.Count);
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
		public void EFormByItself_ChecksAndTypedNames_AreAdded_AndNoneStopsNothing() {
			List<B.EFormField> listFields=new List<B.EFormField> { MakeField("allergy:Latex","X"),MakeField("allergy:Penicillin",""),MakeField("allergy:Aspirin",""),
				MakeField("allergiesOther","Latex, bee stings ,shrimp",B.EnumEFormFieldType.TextField),MakeField("problemsNone","X"),MakeField("problem:Asthma","Y") };
			ImportHealthHistoryRequest request=HealthImports.MakeEFormAuto(20,listFields,listFields,new List<B.Allergy> { new B.Allergy { AllergyNum=31,AllergyDefNum=2 } },
				new List<B.AllergyDef> { new B.AllergyDef { AllergyDefNum=2,Description="penicillin" },new B.AllergyDef { AllergyDefNum=3,Description="Aspirin" },
					new B.AllergyDef { AllergyDefNum=4,Description="Latex" },new B.AllergyDef { AllergyDefNum=9,Description="Other" } },
				new List<B.Disease> { new B.Disease { DiseaseNum=41,DiseaseDefNum=5 },new B.Disease { DiseaseNum=42,DiseaseDefNum=6 } },
				new List<B.DiseaseDef> { new B.DiseaseDef { DiseaseDefNum=5,DiseaseName="Asthma" } },isAllergyAsOther:true,isProblemAsOther:false);
			CollectionAssert.AreEqual(new[] { "Add Latex LeaveOut","Add bee stings Other","Add shrimp Other" },
				request.Allergies!.Select(x => x.Do+" "+(x.Name??x.AllergyNum.ToString())+" "+x.Unlisted).ToList());
			CollectionAssert.AreEqual(new string[0],request.Problems!.Select(x => x.Do).ToList(),"None beside a Yes: the Yes counts, and the patient has it already (bug 125).");
			listFields.Single(x => x.DbLink=="problem:Asthma").ValueString="N";
			B.Disease MakeDisease(long diseaseNum,long diseaseDefNum) => new B.Disease { DiseaseNum=diseaseNum,DiseaseDefNum=diseaseDefNum };
			CollectionAssert.AreEqual(Array.Empty<string>(),HealthImports.MakeEFormAuto(20,listFields,listFields,new List<B.Allergy>(),new List<B.AllergyDef>(),
				new List<B.Disease> { MakeDisease(41,5),MakeDisease(42,6) },new List<B.DiseaseDef> { new B.DiseaseDef { DiseaseDefNum=5,DiseaseName="Asthma" } },isAllergyAsOther:true,isProblemAsOther:false).Problems!.Select(x => x.Do+" "+(x.Name??x.DiseaseNum.ToString())+" "+x.Unlisted).ToList());
			ServeImport();
			Assert.AreEqual("Allergy added: Latex",HealthImports.Import(new object(),5,request)!.Changes[0]);
			Assert.AreEqual("EFormAuto",(string)_kit.GetBody()["Source"]!);
			Assert.AreEqual(20,(long)_kit.GetBody()["EFormNum"]!);
			Assert.IsNull(HealthImports.Import(new object(),5,HealthImports.MakeRequest("EForm",eFormNum:20)),"Nothing to do: nothing is sent.");
		}

		///<summary>Several entries that share "Other": a No to it can't be told of which, and that is said. The rest of what the form says No to is told after the import (EFormImport.GetDeniedTexts).</summary>
		[TestMethod]
		public void EFormByItself_ANoToSeveralOthers_IsSaid_AndNothingIsStopped() {
			List<B.EFormField> listFields=new List<B.EFormField> { MakeField("allergiesOther","kiwi, latex",B.EnumEFormFieldType.TextField),MakeField("allergy:Latex",""),
				MakeField("allergy:Penicillin",""),MakeField("allergy:Other",""),MakeField("problem:Asthma","N",B.EnumEFormFieldType.RadioButtons),MakeField("problem:Other","") };
			List<string> listNotImported=new List<string>();
			ImportHealthHistoryRequest request=HealthImports.MakeEFormAuto(20,listFields,listFields,new List<B.Allergy> { new B.Allergy { AllergyNum=31,AllergyDefNum=1 },
					new B.Allergy { AllergyNum=32,AllergyDefNum=2 },new B.Allergy { AllergyNum=33,AllergyDefNum=2 },new B.Allergy { AllergyNum=34,AllergyDefNum=3,Reaction="Kiwi" },
					new B.Allergy { AllergyNum=35,AllergyDefNum=3,Reaction="Peanut" } },
				new List<B.AllergyDef> { new B.AllergyDef { AllergyDefNum=1,Description="Latex" },new B.AllergyDef { AllergyDefNum=2,Description="Penicillin" },
					new B.AllergyDef { AllergyDefNum=3,Description="Other" } },
				new List<B.Disease> { new B.Disease { DiseaseNum=41,DiseaseDefNum=5 },new B.Disease { DiseaseNum=42,DiseaseDefNum=5 },new B.Disease { DiseaseNum=43,DiseaseDefNum=6,PatNote="Gout" } },
				new List<B.DiseaseDef> { new B.DiseaseDef { DiseaseDefNum=5,DiseaseName="Asthma" },new B.DiseaseDef { DiseaseDefNum=6,DiseaseName="Other" } },true,true,listNotImported);
			Assert.AreEqual((0,0),(request.Allergies!.Count,request.Problems!.Count));
			Assert.AreEqual(B.EFormImport.GetAllergiesNotStoppedText(),listNotImported.Single());
			StringAssert.Contains(B.EFormImport.GetNotImportedMessage(listNotImported),"left these in the chart");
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
