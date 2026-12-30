// READS-TP (docs/port-notes/READS-TP.md, "Letters"): what a letter merge writes of a patient is the same, word by word, from the database and from the stand-in of the API (getLetterMergeData), without a question to the
// database; and a chart letter as it is stored now (getChartLetter). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json.Nodes;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using Crud=OpenPmsDentalBusiness.Crud;
using DbDocument=OpenPmsDentalBusiness.Document;
using DbLetterMerge=OpenPmsDentalBusiness.LetterMerge;
using DbReferral=OpenPmsDentalBusiness.Referral;
using Patient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsApi.Tests {
	public partial class TreatModuleTests {
		///<summary>All that Edit Letter Merge offers.</summary>
		private static readonly string[] _arrayFieldsOfLetters=(
			"PatNum LName FName MiddleI Preferred Title Salutation Address Address2 City State Zip HmPhone WkPhone WirelessPhone Birthdate Email SSN Gender PatStatus Position CreditType BillingType ChartNumber PriProv SecProv FeeSched "
			+"ApptModNote AddrNote EstBalance FamFinUrgNote Guarantor ImageFolder MedUrgNote NextAptNum SchoolName StudentStatus MedicaidID Bal_0_30 Bal_31_60 Bal_61_90 BalOver90 InsEst BalTotal EmployerNum Race County GradeSchool "
			+"GradeLevel Urgency DateFirstVisit Age SiteDescription DateOfLastSavedTP TPResponsPartyNameFL TPResponsPartyAddress TPResponsPartyCityStZip DateRecallDue NextSchedAppt CarrierName CarrierAddress CarrierAddress2 "
			+"CarrierCityStZip SubscriberNameFL SubscriberID referral.LName referral.FName referral.MName referral.Title referral.Address referral.Address2 referral.City referral.ST referral.Zip referral.Telephone referral.Phone2 "
			+"referral.Email referral.IsHidden").Split(' ');

		///<summary>getLetterMergeData, by the words of the specification: a field of the patient or the referral as the record's own GET has it.</summary>
		private static JsonObject GetLetterAnswer(long letterMergeNum,Patient patient,DbReferral? referral,Dictionary<string,JsonNode?> dictOfTheLetter) {
			JsonNode? GetOfRow(ApiRowTable apiRowTable,TableBase row,string column) {
				return ApiRowValues.ToJson(apiRowTable,row).First(x => string.Equals(x.Key,column,StringComparison.OrdinalIgnoreCase)).Value?.DeepClone();
			}
			JsonNode? GetValue(string field) {
				if(dictOfTheLetter.TryGetValue(field,out JsonNode? jsonNode)) {
					return jsonNode?.DeepClone();
				}
				if(field.StartsWith("referral.",StringComparison.Ordinal)) {
					return referral==null ? null : GetOfRow(ApiRowTables.Get<DbReferral>(),referral,field.Substring(9));
				}
				return GetOfRow(ApiRowTables.Get<Patient>(),patient,field);
			}
			return new JsonObject { ["LetterMergeNum"]=letterMergeNum,["PatNum"]=patient.PatNum,["Values"]=ScreenPractice.ToArray(_arrayFieldsOfLetters.Select(x => new JsonObject { ["FieldName"]=x,["Value"]=GetValue(x) })) };
		}

		private static string GetTextOfLetter(Patient patient,DbLetterMerge letterMerge) {
			DataTable table=FormQuery.MakeReadable(LetterMergesQueries.GetLetterMergeInfo(patient,letterMerge),null,false);
			Dictionary<string,string> dictValues=LetterMergesQueries.GetMergeValues(letterMerge,table);
			return string.Join("\n",table.Columns.Cast<DataColumn>().Select(x => x.ColumnName+"="+table.Rows[0][x]))+"\n"+string.Join("\n",dictValues.Select(x => x.Key+": "+x.Value));
		}

		[TestMethod]
		[Timeout(180000)]
		public void ALetter_SaysTheSame_FromTheDatabase_AndFromTheApi() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				ApiRouting.FuncIsReadRoutedOverride=x => false;
				DbLetterMerge letterMerge=new DbLetterMerge { Description="Every field",TemplateName="sample.docx",DataFileName="sample.txt" };
				letterMerge.LetterMergeNum=Crud.LetterMergeCrud.Insert(letterMerge);
				foreach(string field in _arrayFieldsOfLetters) {
					Crud.LetterMergeFieldCrud.Insert(new OpenPmsDentalBusiness.LetterMergeField { LetterMergeNum=letterMerge.LetterMergeNum,FieldName=field });
				}
				LetterMergeFields.RefreshCache();
				CollectionAssert.AreEquivalent(_arrayFieldsOfLetters,letterMerge.Fields);
				string path="/lettermerges/"+letterMerge.LetterMergeNum+"/Data";
				DateTime dateTimeAppt=DateTime.Today.AddDays(20).AddHours(9.5);
				Patient patient=new Patient { LName="Sampleton",FName="Mila",MiddleI="R",Preferred="Mil",Title="Ms.",Address="12 Example Street",City="Newtown",State="WA",Zip="98000",HmPhone="(555)555-0144",Email="mila@example.com",
					Birthdate=DateTime.Today.AddYears(-33).AddDays(-3),Gender=PatientGender.Female,Position=PatientPosition.Married,PatStatus=PatientStatus.Patient,PriProv=_treatDb.Tina.PriProv,BillingType=_treatDb.Tina.BillingType,
					EstBalance=12.5,Bal_0_30=12.5,BalTotal=12.5,InsEst=3,DateFirstVisit=new DateTime(2026,2,3),GradeLevel=(PatientGrade)1,Urgency=(TreatmentUrgency)2,ApptModNote="Line one\r\nline two" };
				patient.PatNum=Crud.PatientCrud.Insert(patient);
				patient.Guarantor=_treatDb.Tina.PatNum;
				Crud.PatientCrud.Update(patient);
				DbReferral referral=new DbReferral { LName="Referrer",FName="Rae",MName="",Title="DDS",Address="5 Sample Road",City="Oldtown",ST="WA",Zip="98001",Telephone="5555550145",EMail="rae@example.com" };
				referral.ReferralNum=Crud.ReferralCrud.Insert(referral);
				Crud.RefAttachCrud.Insert(new RefAttach { PatNum=patient.PatNum,ReferralNum=referral.ReferralNum,RefType=ReferralType.RefFrom,ItemOrder=1 });
				Crud.RecallCrud.Insert(new OpenPmsDentalBusiness.Recall { PatNum=patient.PatNum,RecallTypeNum=PrefC.GetLong(PrefName.RecallTypeSpecialProphy),DateDue=new DateTime(2026,4,9) });
				Crud.AppointmentCrud.Insert(new OpenPmsDentalBusiness.Appointment { PatNum=patient.PatNum,AptStatus=ApptStatus.Scheduled,AptDateTime=dateTimeAppt,Pattern="/X/" });
				Crud.TreatPlanCrud.Insert(new OpenPmsDentalBusiness.TreatPlan { PatNum=patient.PatNum,TPStatus=TreatPlanStatus.Saved,DateTP=new DateTime(2026,5,6),ResponsParty=_treatDb.Dave.PatNum,Heading="Saved" });
				Patient patientBare=_treatDb.Nora;//none of these
				Dictionary<string,JsonNode?> dictOfTheLetter=new Dictionary<string,JsonNode?> {
					["Guarantor"]="Tina Sampleton",["Race"]="",["Age"]=patient.Birthdate.ToString("yyyy-MM-dd"),["NextAptNum"]=null,["SiteDescription"]=null,["GradeSchool"]=null,
					["DateOfLastSavedTP"]="2026-05-06",["TPResponsPartyNameFL"]="Dave Sampleton",["TPResponsPartyAddress"]="",["TPResponsPartyCityStZip"]=",  ",["DateRecallDue"]="2026-04-09",
					["NextSchedAppt"]=JsonValue.Create(PracticeClock.ToApi(dateTimeAppt)),["CarrierName"]=null,["CarrierAddress"]=null,["CarrierAddress2"]=null,["CarrierCityStZip"]=null,["SubscriberNameFL"]=null,["SubscriberID"]=null };
				Dictionary<string,JsonNode?> dictBare=dictOfTheLetter.ToDictionary(x => x.Key,x => (JsonNode?)null);
				dictBare["Guarantor"]="Nora Sampleton";
				dictBare["Race"]="";
				dictBare["Age"]=patientBare.Birthdate.ToString("yyyy-MM-dd");
				foreach((Patient patientLetter,DbReferral? referralLetter,Dictionary<string,JsonNode?> dict) in new[] { (patient,(DbReferral?)referral,dictOfTheLetter),(patientBare,null,dictBare) }) {
					ApiRouting.FuncIsReadRoutedOverride=x => false;
					Patient patientStored=Crud.PatientCrud.SelectOne(patientLetter.PatNum);
					string textDb=GetTextOfLetter(patientStored,letterMerge);
					moduleRig.Kit!.Lists.Documents[path]=GetLetterAnswer(letterMerge.LetterMergeNum,patientStored,referralLetter==null ? null : Crud.ReferralCrud.SelectOne(referralLetter.ReferralNum),dict);
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
					moduleRig.TakeCalls();
					string textApi="";
					List<string> listCommands=Watch(() => textApi=GetTextOfLetter(patientStored,letterMerge));
					Assert.AreEqual(textDb,textApi,patientLetter.FName);
					Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
					CollectionAssert.AreEqual(new[] { "GET "+path },moduleRig.TakeCalls());
					Console.WriteLine(textApi+"\n");
				}
				//One that is missing is a broken answer, not an empty place in the letter
				JsonArray arrayValues=moduleRig.Kit!.Lists.Documents[path]["Values"]!.AsArray();
				arrayValues.Remove(arrayValues.First(x => (string)x!["FieldName"]! =="LName"));
				StringAssert.Contains(Assert.Throws<ApiException>(() => LetterMergesQueries.GetLetterMergeInfo(patient,letterMerge)).Message,"LName");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void AChartLetter_IsReadAsItIsStoredNow() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				ApiRouting.FuncIsReadRoutedOverride=x => false;
				DateTime dateTime=new DateTime(2026,6,7,10,20,0);
				DbDocument document=new DbDocument { PatNum=_treatDb.Tina.PatNum,DateCreated=dateTime,Description="Letter of thanks",ProvNum=_treatDb.Tina.PriProv,FileName="letter.docx",ImgType=ImageType.File,ChartLetterStatus=(byte)EnumChartLetterStatus.Superseded,
					ChartLetterHash="0123abcd",Note="A note",Signature="sig",SigIsTopaz=true,RawBase64="",Thumbnail="",ToothNumbers="",ExternalGUID="" };
				document.DocNum=Crud.DocumentCrud.Insert(document);
				string path="/documents/"+document.DocNum+"/ChartLetter";
				moduleRig.Kit!.Lists.Documents[path]=new JsonObject { ["DocNum"]=document.DocNum,["PatNum"]=document.PatNum,["Description"]=document.Description,["DateCreated"]=JsonValue.Create(PracticeClock.ToApi(dateTime)),
					["ProvNum"]=document.ProvNum,["UserNum"]=null,["FileName"]=document.FileName,["Status"]="Superseded",["ChartLetterHash"]=document.ChartLetterHash,["IsSigned"]=true,["ETag"]="\"1\"",["File"]="Match",["FileHash"]="0123abcd",
					["Valid"]=true,["Note"]=document.Note,["Signature"]=document.Signature,["SigIsTopaz"]=true };
				string ToText(DbDocument x) => string.Join("|",x.DocNum,x.PatNum,x.DateCreated,x.Description,x.ProvNum,x.UserNum,x.FileName,x.ImgType,x.DocCategory,x.ChartLetterStatus,x.ChartLetterHash,x.Note,x.Signature,x.SigIsTopaz);
				string textDb=ToText(ChartLetters.GetOne(document.DocNum));
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Images;
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
				moduleRig.TakeCalls();
				List<string> listCommands=Watch(() => Assert.AreEqual(textDb,ToText(ChartLetters.GetOne(document.DocNum))));
				Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
				CollectionAssert.AreEqual(new[] { "GET "+path },moduleRig.TakeCalls());
				moduleRig.Kit.Lists.Documents[path].Remove("Signature");
				Assert.Throws<ApiException>(() => ChartLetters.GetOne(document.DocNum),"The box would show no signature where there is one.");
				moduleRig.Kit.Lists.Documents.Remove(path);
				Assert.IsNull(ChartLetters.GetOne(document.DocNum));
			});
		}
	}
}
