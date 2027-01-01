// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, 3.9, 4.12, 4.13 and section 11): the EHR's records of a patient through the OpenPMS API: what is sent, what the rows hold
// afterwards, a refusal, and the writers no routed save may call. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClinicalEhrTests {
		private static readonly DateTime _date=new DateTime(2026,3,4);
		private ClinicalKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new ClinicalKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		#region Plain rows
		///<summary>One table: added by its business class, one column changed by its window (HealthSaves.SaveRow), refused once somebody else changed it, deleted.</summary>
		private void Walk<T>(T row,Func<T,long> funcInsert,Action<T> actionChange,Action<long> actionDelete,string columnChanged) where T:B.TableBase,new() {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			string name=typeof(T).Name;
			long key=funcInsert(row);
			Assert.AreEqual(key,apiRowTable.FieldKey.GetValue(row),name+": the new key is put into the row.");
			T rowOld=SetupListsKit.Copy(row);
			_kit.TakeRequests();
			Assert.IsFalse(HealthSaves.SaveRow(row,rowOld,isNew:false),name);
			Assert.AreEqual(0,_kit.TakeRequests().Count,name+": nothing changed, nothing is sent.");
			actionChange(row);
			Assert.IsTrue(HealthSaves.SaveRow(row,rowOld,isNew:false),name);
			CollectionAssert.AreEqual(new[] { columnChanged },_kit.GetBody().Select(x => x.Key).ToList(),name);
			T rowNew=SetupListsKit.Copy(row);
			actionChange(rowNew);
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => HealthSaves.SaveRow(rowNew,rowOld,isNew:false),name);
			_kit.TakeRequests();
			actionDelete(key);
			Assert.IsNull(_kit.Rows.Get(apiRowTable,key),name);
			CollectionAssert.AreEqual(new[] { "GET "+apiRowTable.Collection+"/"+key,"DELETE "+apiRowTable.Collection+"/"+key },_kit.TakeRequests(),name);
		}

		[TestMethod]
		public void ThePatientsRecords_Routed_EveryWriterThroughTheApi_WithNoDatabase() {
			Walk(new B.EhrMeasureEvent { PatNum=5,DateTEvent=_date,EventType=B.EhrMeasureEventType.TobaccoUseAssessed,MoreInfo="" },B.EhrMeasureEvents.Insert,x => x.MoreInfo+="n",
				x => B.EhrMeasureEvents.Delete(new B.EhrMeasureEvent { EhrMeasureEventNum=x }),"MoreInfo");
			Walk(new B.EhrCarePlan { PatNum=5,DatePlanned=_date,SnomedEducation="311401005" },B.EhrCarePlans.Insert,x => x.Instructions+="Brush. ",B.EhrCarePlans.Delete,"Instructions");
			Walk(new B.Encounter { PatNum=5,ProvNum=2,DateEncounter=_date,CodeValue="D0120",CodeSystem="CDT" },B.Encounters.Insert,x => x.Note+="n",B.Encounters.Delete,"Note");
			Walk(new B.Intervention { PatNum=5,ProvNum=2,DateEntry=_date,CodeValue="99406",CodeSystem="CPT" },B.Interventions.Insert,x => x.Note+="n",B.Interventions.Delete,"Note");
			Walk(new B.EhrAptObs { AptNum=9,IdentifyingCode=B.EhrAptObsIdentifier.CheifComplaint,ValType=B.EhrAptObsType.Text,ValReported="Toothache" },B.EhrAptObses.Insert,
				x => x.ValReported+=".",B.EhrAptObses.Delete,"ValReported");
			Walk(new B.EhrAmendment { PatNum=5,Source=B.AmendmentSource.Patient,SourceName="Example",Description="Address" },B.EhrAmendments.Insert,x => x.Description+="n",
				B.EhrAmendments.Delete,"Description");
		}

		[TestMethod]
		public void TheEhrsSetup_Routed_EveryWriterThroughTheApi_WithNoDatabase() {
			Walk(new B.EhrTrigger { Description="Example" },B.EhrTriggers.Insert,x => x.Instructions+="n",B.EhrTriggers.Delete,"Instructions");
			Walk(new B.ReminderRule { ReminderCriterion=B.EhrCriterion.Age,CriterionValue=">65",Message="Example" },B.ReminderRules.Insert,x => x.Message+="n",B.ReminderRules.Delete,
				"Message");
			Walk(new B.EduResource { DiseaseDefNum=4,ResourceUrl="https://example.com" },B.EduResources.Insert,x => x.ResourceUrl+="/a",B.EduResources.Delete,"ResourceUrl");
			Walk(new B.VaccineDef { CVXCode="08",VaccineName="Example",DrugManufacturerNum=3 },B.VaccineDefs.Insert,x => x.VaccineName+="n",B.VaccineDefs.Delete,"VaccineName");
			Walk(new B.DrugManufacturer { ManufacturerCode="EX",ManufacturerName="Example" },B.DrugManufacturers.Insert,x => x.ManufacturerName+="n",B.DrugManufacturers.Delete,
				"ManufacturerName");
			Walk(new B.EhrProvKey { LName="Example",FName="Pat",YearValue=26 },B.EhrProvKeys.Insert,x => x.ProvKey+="n",B.EhrProvKeys.Delete,"ProvKey");
			Walk(new B.DrugUnit { UnitIdentifier="mL",UnitText="milliliter" },B.DrugUnits.Insert,x => x.UnitText+="s",B.DrugUnits.Delete,"UnitText");
		}

		///<summary>The window shows the program's own words, as without the API.</summary>
		[TestMethod]
		public void AVaccineAUnitOrAManufacturerInUse_IsRefusedInTheProgramsWords() {
			foreach((Action<long> actionDelete,B.TableBase row,ApiRowTable apiRowTable,string text) in new (Action<long>,B.TableBase,ApiRowTable,string)[] {
				(B.VaccineDefs.Delete,new B.VaccineDef(),ApiRowTables.Get<B.VaccineDef>(),"Cannot delete: VaccineDef is in use by VaccinePat."),
				(B.DrugManufacturers.Delete,new B.DrugManufacturer(),ApiRowTables.Get<B.DrugManufacturer>(),"Cannot delete: DrugManufacturer is in use by VaccineDef."),
				(B.DrugUnits.Delete,new B.DrugUnit(),ApiRowTables.Get<B.DrugUnit>(),"Cannot delete: DrugUnit is in use by VaccinePat.") })
			{
				_kit.Api.Documents[apiRowTable.Collection+"/3"]=ApiRowValues.ToJson(apiRowTable,row);
				_kit.Api.Serve(apiRowTable.Delete!,call => throw new FakeSetupListsApi.Refusal(409,"in_use","In use."),call => apiRowTable.Collection+"/3");
				Assert.AreEqual(text,Assert.ThrowsExactly<ApplicationException>(() => actionDelete(3)).Message);
			}
		}

		[TestMethod]
		public void DecisionSupportPermissions_OnlyWhatChanged_AlsoOfAUserWithoutARow() {
			_kit.Api.Serve(ApiOperations.SaveCdsPermissions,call => new JsonObject { ["Items"]=new JsonArray() });
			List<B.CDSPermission> listCDSPermissions=new List<B.CDSPermission> { new B.CDSPermission { CDSPermissionNum=1,UserNum=7,ShowCDS=true,VitalCDS=true } };
			B.CDSPermissions.AddMissing(listCDSPermissions,new long[] { 7,8,9 });
			CollectionAssert.AreEqual(new long[] { 1,-8,-9 },listCDSPermissions.Select(x => x.CDSPermissionNum).ToArray());
			List<B.CDSPermission> listCDSPermissionsOld=listCDSPermissions.Select(x => x.Copy()).ToList();
			EhrSetupSaves.SaveCdsPermissions(listCDSPermissions,listCDSPermissionsOld);
			Assert.AreEqual(0,_kit.TakeRequests().Count,"Nothing changed.");
			listCDSPermissions[0].ShowCDS=false;
			listCDSPermissions[2].SetupCDS=true;
			EhrSetupSaves.SaveCdsPermissions(listCDSPermissions,listCDSPermissionsOld);
			ClinicalKit.AssertJson("{\"Items\":[{\"UserNum\":7,\"ShowCDS\":false},{\"UserNum\":9,\"SetupCDS\":true}]}",_kit.GetBody());
			CollectionAssert.AreEqual(new[] { "POST /cdspermissions/Save" },_kit.TakeRequests());
		}

		[TestMethod]
		public void ThePracticesIdentifiers_OnlyTheChangedOnes_AlsoOfAKindWithoutARow() {
			_kit.Api.Serve(ApiOperations.SaveOidInternals,call => new JsonObject { ["Items"]=new JsonArray() });
			List<B.OIDInternal> listOIDInternals=new List<B.OIDInternal> { new B.OIDInternal { OIDInternalNum=1,IDType=B.IdentifierType.Root,IDRoot="2.25.1" } };
			B.OIDInternals.AddMissing(listOIDInternals);
			Assert.AreEqual(Enum.GetValues<B.IdentifierType>().Length,listOIDInternals.Count);
			List<B.OIDInternal> listOIDInternalsOld=listOIDInternals.Select(x => x.Copy()).ToList();
			List<B.OIDInternal> listStored=listOIDInternalsOld.Select(x => x.Copy()).ToList();
			void Save() => EhrSetupSaves.SaveOids(listOIDInternals,listOIDInternalsOld,() => listStored);
			Save();
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			listOIDInternals.First(x => x.IDType==B.IdentifierType.Patient).IDRoot="2.25.1.2";
			listStored.First(x => x.IDType==B.IdentifierType.Root).IDRoot="2.25.7";//of somebody else: it stays
			Save();
			ClinicalKit.AssertJson("{\"Items\":[{\"IDType\":\"Patient\",\"IDRoot\":\"2.25.1.2\"}]}",_kit.GetBody());
			listStored.First(x => x.IDType==B.IdentifierType.Patient).IDRoot="2.25.9";
			ApiFieldsChangedException ex=Assert.ThrowsExactly<ApiFieldsChangedException>(Save);
			Assert.AreEqual("Patient",ex.Stored.Single().Key);
			ex.Accept();
			Save();
			ClinicalKit.AssertJson("{\"Items\":[{\"IDType\":\"Patient\",\"IDRoot\":\"2.25.1.2\"}]}",_kit.GetBody());
		}

		[TestMethod]
		public void TheHieSettings_AreOneList_ANewClinicsIsAdded() {
			ApiRowTable apiRowTable=ApiRowTables.Get<B.HieClinic>();
			B.HieClinic hieClinic=new B.HieClinic(0,TimeSpan.FromHours(21),isEnabled:true,pathExportCCD:"example");
			hieClinic.HieClinicNum=_kit.Rows.Add(apiRowTable,ClinicalKit.ToJson(hieClinic));
			List<B.HieClinic> listOld=new List<B.HieClinic> { SetupListsKit.Copy(hieClinic) };
			hieClinic.TimeOfDayExportCCD=TimeSpan.FromHours(22);
			ApiRows.Sync(new List<B.HieClinic> { hieClinic,new B.HieClinic(4,TimeSpan.FromHours(20),isEnabled:false) },listOld);
			CollectionAssert.AreEqual(new[] { "GET /hieclinics/All","PUT /hieclinics" },_kit.TakeRequests());
			CollectionAssert.AreEqual(new[] { "22:00:00","20:00:00" },_kit.Rows.GetAll(apiRowTable).Select(x => (string)x["TimeOfDayExportCCD"]!).ToList());
		}

		[TestMethod]
		public void TheOtherWriters_AreRoutedToo() {
			B.EhrNotPerformed ehrNotPerformed=new B.EhrNotPerformed { PatNum=5,ProvNum=2,DateEntry=_date,CodeValue="39156-5",CodeSystem="LOINC" };
			Assert.IsTrue(B.EhrNotPerformeds.Insert(ehrNotPerformed)>0);
			ehrNotPerformed.Note="Refused";
			B.EhrNotPerformeds.Update(ehrNotPerformed);
			ClinicalKit.AssertJson("{\"Note\":\"Refused\"}",_kit.GetBody());
			B.EhrMeasureEvents.CreateEventForPat(5,B.EhrMeasureEventType.SummaryOfCareProvidedToDrElectronic);
			Assert.AreEqual("SummaryOfCareProvidedToDrElectronic",(string)_kit.GetBody()["EventType"]!);
			B.EhrSummaryCcd ehrSummaryCcd=new B.EhrSummaryCcd { PatNum=5,DateSummary=_date,ContentSummary="<ClinicalDocument/>" };
			B.EhrSummaryCcds.Insert(ehrSummaryCcd);
			Assert.AreEqual("<ClinicalDocument/>",(string)_kit.GetBody()["ContentSummary"]!);
		}

		[TestMethod]
		public void WhatNoRoutedSaveMayCall_StopsAndNamesItself() {
			foreach((Action action,string name) in new (Action,string)[] {
				(() => B.VaccinePats.Insert(new B.VaccinePat()),"VaccinePats.Insert"),(() => B.VaccinePats.Update(new B.VaccinePat()),"VaccinePats.Update"),
				(() => B.VaccineObses.Insert(new B.VaccineObs()),"VaccineObses.Insert"),(() => B.VaccineObses.Update(new B.VaccineObs()),"VaccineObses.Update"),
				(() => B.VaccineObses.Delete(3),"VaccineObses.Delete"),(() => B.VaccineObses.DeleteForVaccinePat(3),"VaccineObses.DeleteForVaccinePat"),
				(() => B.EhrMeasureEvents.InsertMany(new List<B.EhrMeasureEvent>()),"EhrMeasureEvents.InsertMany"),
				(() => B.EhrSummaryCcds.Update(new B.EhrSummaryCcd()),"EhrSummaryCcds.Update"),
				(() => B.CDSPermissions.Insert(new B.CDSPermission()),"CDSPermissions.Insert"),(() => B.CDSPermissions.Update(new B.CDSPermission()),"CDSPermissions.Update"),
				(() => B.OIDInternals.InsertMissingValues(),"OIDInternals.InsertMissingValues"),(() => B.OIDInternals.Update(new B.OIDInternal()),"OIDInternals.Update"),
				(() => B.HieClinics.Insert(new B.HieClinic()),"HieClinics.Insert"),(() => B.HieClinics.Update(new B.HieClinic()),"HieClinics.Update"),
				(() => B.HieClinics.Delete(3),"HieClinics.Delete"),(() => B.HieClinics.Sync(new List<B.HieClinic>()),"HieClinics.Sync") })
			{
				StringAssert.StartsWith(Assert.ThrowsExactly<InvalidOperationException>(action,name).Message,name+" ");
			}
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}
		#endregion Plain rows

		#region Vaccines
		private void ServeVaccine() {
			_kit.Api.Serve(ApiOperations.SaveVaccinePat,call => {
				long num=(long?)call.Body["VaccinePatNum"]??41;
				JsonObject jsonObject=ClinicalKit.ToJson(new B.VaccinePat { VaccinePatNum=num,PatNum=5,LotNumber=(string)call.Body["LotNumber"]! });
				jsonObject["Observations"]=new JsonArray(call.Body["Observations"]!.AsArray().Select((x,i) => (JsonNode)ClinicalKit.ToJson(new B.VaccineObs { VaccineObsNum=51+i,
					VaccinePatNum=num,ValReported=(string)x!["ValReported"]!,VaccineObsNumGroup=51 })).ToArray());
				_kit.Api.Documents["/vaccinepats/"+num+"/Whole"]=jsonObject;
				return jsonObject.DeepClone();
			},call => (long?)call.Body["VaccinePatNum"]>0 ? "/vaccinepats/"+call.Body["VaccinePatNum"]+"/Whole" : "");
		}

		[TestMethod]
		public void AVaccine_IsOneSave_WithItsObservations_AndTheirGroups() {
			ServeVaccine();
			B.VaccinePat vaccinePat=new B.VaccinePat { PatNum=5,VaccineDefNum=2,LotNumber="A1",AdministeredAmt=0.125f,DateTimeStart=_date.AddHours(9) };
			List<B.VaccineObs> listVaccineObses=new[] { "1","2","3" }.Select(x => new B.VaccineObs { VaccinePatNum=-1,ValReported=x,ValType=B.VaccineObsType.Numeric }).ToList();
			//The first and the third are one group, named by the third.
			EhrSaves.SaveVaccine(vaccinePat,listVaccineObses,new List<B.VaccineObs> { listVaccineObses[2],listVaccineObses[1],listVaccineObses[2] },"");
			Assert.AreEqual(41,vaccinePat.VaccinePatNum);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual(5,(long)body["PatNum"]!);
			Assert.IsFalse(body.ContainsKey("UserNum"),"The signed-in user enters it.");
			Assert.AreEqual(0.125,(double)body["AdministeredAmt"]!,"A dose is no money.");
			CollectionAssert.AreEqual(new[] { 2,1,2 },body["Observations"]!.AsArray().Select(x => (int)x!["Group"]!).ToArray());
			Assert.IsNull(body["Observations"]![0]!["VaccineObsNum"]);
			CollectionAssert.AreEqual(new[] { "POST /vaccinepats/Save" },_kit.TakeRequests());
			//Opened again, and saved as it is now.
			B.VaccinePat vaccinePatOpened=EhrSaves.GetVaccine(41,out List<B.VaccineObs> listOpened,out string eTag);
			CollectionAssert.AreEqual(new long[] { 51,51,51 },listOpened.Select(x => x.VaccineObsNumGroup).ToArray());
			vaccinePatOpened.LotNumber="A2";
			listOpened.RemoveAt(1);
			EhrSaves.SaveVaccine(vaccinePatOpened,listOpened,listOpened,eTag);
			body=_kit.GetBody();
			Assert.IsFalse(body.ContainsKey("PatNum"),"A vaccine stays its patient's.");
			CollectionAssert.AreEqual(new long[] { 51,53 },body["Observations"]!.AsArray().Select(x => (long)x!["VaccineObsNum"]!).ToArray());
			//Somebody else saved it since that window opened.
			vaccinePatOpened.LotNumber="A3";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => EhrSaves.SaveVaccine(vaccinePatOpened,listOpened,listOpened,eTag));
		}

		[TestMethod]
		public void AVaccine_IsDeleted_WithItsObservations_ByOneRequest() {
			long key=_kit.Rows.Add(ApiRowTables.Get<B.VaccinePat>(),ClinicalKit.ToJson(new B.VaccinePat { PatNum=5 }));
			B.VaccinePats.Delete(key);
			CollectionAssert.AreEqual(new[] { "GET /vaccinepats/"+key,"DELETE /vaccinepats/"+key },_kit.TakeRequests());
		}
		#endregion Vaccines

		#region The scan of an amendment
		[TestMethod]
		public void AScan_ReplacesTheOneTheUserSaw_AndIsDeleted_TheAmendmentStays() {
			B.EhrAmendment ehrAmendment=new B.EhrAmendment { EhrAmendmentNum=61,PatNum=5,SourceName="Example",Description="Address",FileName="old.jpg" };
			_kit.Store(ehrAmendment);
			_kit.ServeRow<B.EhrAmendment>(ApiOperations.SaveEhrAmendmentFile,(call,jsonObject) => jsonObject["FileName"]="new"+(string)call.Body["Extension"]!);
			_kit.Api.Serve(ApiOperations.DeleteEhrAmendmentFile,call => {
				_kit.Api.Documents["/ehramendments/61"]["FileName"]="";
				return null;
			},call => "/ehramendments/61");
			string path=Path.Combine(Path.GetTempPath(),"amendment_"+Guid.NewGuid().ToString("N")+".pdf");
			File.WriteAllBytes(path,new byte[] { 1,2,3 });
			B.EhrAmendment ehrAmendmentNew;
			try {
				ehrAmendmentNew=B.EobAmendmentFiles.ReplaceAmendmentFile(ehrAmendment,path);
			}
			finally {
				File.Delete(path);
			}
			Assert.AreEqual("new.pdf",ehrAmendmentNew.FileName);
			Assert.AreEqual("old.jpg",ehrAmendment.FileName);
			CollectionAssert.AreEqual(new byte[] { 1,2,3 },_kit.Api.ListFiles.Single().file);
			CollectionAssert.AreEqual(new[] { "GET /ehramendments/61","POST /ehramendments/61/File" },_kit.TakeRequests());
			//The window that still shows the old file neither replaces nor deletes the new one.
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => B.EobAmendmentFiles.DeleteAmendmentFile(ehrAmendment));
			CollectionAssert.AreEqual(new[] { "GET /ehramendments/61" },_kit.TakeRequests());
			B.EobAmendmentFiles.DeleteAmendmentFile(ehrAmendmentNew);
			Assert.AreEqual("",ehrAmendmentNew.FileName);
			CollectionAssert.AreEqual(new[] { "GET /ehramendments/61","DELETE /ehramendments/61/File" },_kit.TakeRequests());
		}
		#endregion The scan of an amendment

		#region Encounters
		[TestMethod]
		public void TheEncounterTool_IsOneRequest_AndSaysHowMany() {
			_kit.Api.Serve(ApiOperations.CreateEncountersFromProcedures,call => new JsonObject { ["Count"]=12 });
			Assert.AreEqual(12,B.Encounters.InsertEncsFromProcDates(_date,_date.AddDays(30),"D0120","CDT"));
			ClinicalKit.AssertJson("{\"DateFrom\":\"2026-03-04\",\"DateTo\":\"2026-04-03\",\"CodeValue\":\"D0120\",\"CodeSystem\":\"CDT\"}",_kit.GetBody());
			CollectionAssert.AreEqual(new[] { "POST /encounters/CreateFromProcedures" },_kit.TakeRequests());
		}
		#endregion Encounters

		#region The windows
		///<summary>A counted event, a list's Delete or a window's save that the API refuses is shown, and never ends the program.</summary>
		[TestMethod]
		public void NoWindow_WritesTheseTables_WithoutShowingARefusal() {
			string[] arrayClasses=new[] { "EhrMeasureEvents","EhrCarePlans","Encounters","Interventions","EhrAptObses","EhrAmendments","VaccinePats","VaccineObses","EhrSummaryCcds","EhrNotPerformeds",
				"EhrTriggers","ReminderRules","EduResources","VaccineDefs","DrugManufacturers","DrugUnits","EhrProvKeys","CDSPermissions","OIDInternals",
				"SchoolClasses","SchoolCourses","ReqStudents","GradingScales","GradingScaleItems","EvaluationDefs","EvaluationCriterionDefs","Evaluations","EvaluationCriterions" };
			List<string> listFound=new List<string>();
			foreach(string file in Directory.GetFiles(Path.Combine(ApiAreaTests.FindRepoRoot(),"OpenPmsDental","Forms"),"*.cs")
				.Concat(Directory.GetFiles(Path.Combine(ApiAreaTests.FindRepoRoot(),"WpfControlsOD","Frms"),"*.cs")))
			{
				string[] arrayLines=File.ReadAllLines(file);
				for(int i=0;i<arrayLines.Length;i++) {
					string line=arrayLines[i].Trim();
					if(line.StartsWith("//",StringComparison.Ordinal) || line.Contains("TrySave(")
						|| !arrayClasses.Any(x => line.Contains(x+".Insert") || line.Contains(x+".Update(") || line.Contains(x+".Delete")))
					{
						continue;
					}
					//Else only where the area is off: beside or after the branch of the routed save.
					int start=Array.FindLastIndex(arrayLines,i,x => x.StartsWith("\t\tp",StringComparison.Ordinal) && x.Contains("(") && x.TrimEnd().EndsWith("{",StringComparison.Ordinal));
					string method=string.Join("\n",arrayLines.Skip(start).Take(i-start));
					bool isShown=arrayLines.Skip(i+1).Take(4).Any(x => x.Trim().StartsWith("catch(Exception",StringComparison.Ordinal));
					if(Path.GetFileName(file)=="FormRxEdit.cs" && method.Contains("private void SaveMedication(bool isFirst) {")) {//called only where the area is off
						StringAssert.Contains(string.Join("\n",arrayLines),"if(!ClinicalCalls.IsOn() && RxDefNum!=0 && (isNewWas || MedOrderNum!=0 || _isMedicationMissing)) {\n\t\t\t\ttry {\n\t\t\t\t\tSaveMedication(");
						continue;
					}
					if(!method.Contains("ClinicalCalls.IsOn()") && !isShown) {
						listFound.Add(Path.GetFileName(file)+":"+(i+1)+" "+line);
					}
				}
			}
			Assert.AreEqual("",string.Join("\r\n",listFound));
			//Its window also adds: an explanation given for no patient.
			StringAssert.Contains(ApiAreaTests.ReadSource("OpenPmsDental","Forms","FormEhrMeasureEventEdit.cs"),"HealthSaves.SaveRow(_measureEventCur,ehrMeasureEventOld,_measureEventCur.IsNew)");
		}
		#endregion The windows
	}
}
