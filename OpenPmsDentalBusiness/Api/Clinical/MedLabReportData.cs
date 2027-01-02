// READS-EHR, part 6 (docs/port-notes/READS-EHR.md): one medical lab as Medical Lab Edit shows it, from one answer (getMedLabReport): all reports of the specimen with their results, the laboratories, the patient, and whose
// the laboratory's message is. The history of a result comes from the same answer. By the switch of the area (ApiRouting.AreasReadInThisBuild).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbMedLab=OpenPmsDentalBusiness.MedLab;
using DbMedLabFacility=OpenPmsDentalBusiness.MedLabFacility;
using DbMedLabResult=OpenPmsDentalBusiness.MedLabResult;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public sealed class MedLabReportData {
		private readonly Dictionary<long,List<long>> _dictFacilityNums;
		private readonly Dictionary<long,DbMedLabFacility> _dictFacilities;
		private readonly Dictionary<long,string> _dictDifferences;
		private readonly List<DbMedLabResult> _listMedLabResults;

		///<summary>The latest first, each with its results, so that nothing is read when they are used.</summary>
		public List<DbMedLab> MedLabs { get; }
		///<summary>Null while the lab is attached to no patient. Not the whole row, and never saved: number, names, birth date, gender, and of the social security number what this user is shown.</summary>
		public Patient? Patient { get; }

		///<summary>The report's version as it was read, for its deletion; "" when it is not known.</summary>
		public string ETag { get; set; }="";

		///<summary>Throws ApiException (invalid_answer) when it cannot be used.</summary>
		public MedLabReportData(JsonObject jsonObject) {
			MedLabReport medLabReport;
			try {
				medLabReport=jsonObject.Deserialize<MedLabReport>(ApiJson.Options)??throw new JsonException();
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException || ex is FormatException) {
				throw MakeInvalid("the answer");//the reason could quote a value
			}
			if(medLabReport.Reports.Count==0) {
				throw MakeInvalid("Reports");
			}
			MedLabs=medLabReport.Reports.Select(ToMedLab).ToList();
			_dictDifferences=medLabReport.Reports.ToDictionary(x => x.MedLabNum,x => x.PatientDifference switch {
				null => "",
				"Name" => "name",
				"Birthdate" => "birth date",
				"NameAndBirthdate" => "name and birth date",
				_ => throw MakeInvalid("PatientDifference"),//a warning that nobody understands must not be left out
			});
			_listMedLabResults=medLabReport.Results.Select(ToResult).ToList();
			foreach(DbMedLab medLab in MedLabs) {
				medLab.ListMedLabResults=_listMedLabResults.FindAll(x => x.MedLabNum==medLab.MedLabNum);
			}
			if(_listMedLabResults.Exists(x => !MedLabs.Exists(y => y.MedLabNum==x.MedLabNum))) {
				throw MakeInvalid("Results");
			}
			_dictFacilityNums=medLabReport.Results.ToDictionary(x => x.MedLabResultNum,x => x.FacilityNums);
			_dictFacilities=medLabReport.Facilities.ToDictionary(x => x.MedLabFacilityNum??0,x => new DbMedLabFacility { MedLabFacilityNum=x.MedLabFacilityNum??0,FacilityName=x.FacilityName??"",Address=x.Address??"",City=x.City??"",
				State=x.State??"",Zip=x.Zip??"",Phone=x.Phone??"",DirectorTitle=x.DirectorTitle??"",DirectorLName=x.DirectorLName??"",DirectorFName=x.DirectorFName??"" });
			if(_dictFacilityNums.Values.SelectMany(x => x).Any(x => !_dictFacilities.ContainsKey(x))) {
				throw MakeInvalid("Facilities");
			}
			if(medLabReport.Patient is MedLabReportPatient medLabReportPatient) {
				Patient=new Patient { PatNum=medLabReportPatient.PatNum,LName=medLabReportPatient.LName,FName=medLabReportPatient.FName,MiddleI=medLabReportPatient.MiddleI,Preferred=medLabReportPatient.Preferred,
					SSN=medLabReportPatient.SSN,Birthdate=medLabReportPatient.Birthdate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,Gender=Parse<PatientGender>(medLabReportPatient.Gender,"Gender") };
				if(!((JsonObject)jsonObject["Patient"]!).ContainsKey("Birthdate")) {//left out for this user; null is that none is stored
					Patient.SetColumnsNotKnown(new[] { nameof(OpenPmsDentalBusiness.Patient.Birthdate) });
				}
			}
		}

		///<summary>For a caller that waits for the answer. Null: there is no such lab any more. Throws ApiException.</summary>
		public static MedLabReportData? Read(long medLabNum) {
			try {
				ApiResponse<JsonObject> apiResponse=SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.GetMedLabReport) { PathValues=SetupListCalls.Path("MedLabNum",medLabNum) });
				return new MedLabReportData(apiResponse.Value!) { ETag=apiResponse.ETag };
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}

		///<summary>For the printed report: the orders of the specimen and the results shown of them, from whichever this build reads. None when the lab is gone. Throws ApiException.</summary>
		public static List<DbMedLab> ReadToPrint(DbMedLab medLab,out List<DbMedLabResult> listMedLabResults) {
			if(!ApiRouting.IsReadRouted(ApiArea.Clinical)) {
				List<DbMedLab> listMedLabs=OpenPmsDentalBusiness.MedLabs.GetForPatAndSpecimen(medLab.PatNum,medLab.SpecimenID,medLab.SpecimenIDFiller);//should always be at least one MedLab
				MedLabFacilities.GetFacilityList(listMedLabs,out listMedLabResults);
				return listMedLabs;
			}
			listMedLabResults=new List<DbMedLabResult>();
			MedLabReportData? medLabReportData=Read(medLab.MedLabNum);
			medLabReportData?.GetFacilityList(out listMedLabResults);
			return medLabReportData?.MedLabs??new List<DbMedLab>();
		}

		///<summary>As MedLabFacilities.GetFacilityList from the database.</summary>
		public List<DbMedLabFacility> GetFacilityList(out List<DbMedLabResult> listMedLabResults) {
			listMedLabResults=MedLabFacilities.GetResultsShown(MedLabs.SelectMany(x => _listMedLabResults.FindAll(y => y.MedLabNum==x.MedLabNum)));
			return MedLabFacilities.NumberFacilities(listMedLabResults,x => _dictFacilityNums[x],x => _dictFacilities[x]);
		}

		///<summary>What of the laboratory's message is not the patient's, in the words of MedLabPatientCheck.GetDifference; "" for the same patient. Worked out by the service, which knows the charts merged into
		///theirs, and with the values as they are stored, also where this user is not shown them.</summary>
		public string GetDifference(DbMedLab medLab) {
			return _dictDifferences[medLab.MedLabNum];
		}

		///<summary>As MedLabResults.GetResultHist: all results of the specimen with the same observation, itself included.</summary>
		public List<DbMedLabResult> GetHistory(DbMedLabResult medLabResult) {
			return _listMedLabResults.Where(x => x.ObsID==medLabResult.ObsID && x.ObsIDSub==medLabResult.ObsIDSub).OrderBy(x => x.ResultStatus.ToString(),StringComparer.Ordinal).ThenByDescending(x => x.DateTimeObs)
				.ThenByDescending(x => x.MedLabResultNum).ToList();
		}

		private static DbMedLab ToMedLab(MedLabReportOrder x) {
			return new DbMedLab { MedLabNum=x.MedLabNum,ProvNum=x.ProvNum??0,SendingApp=x.SendingApp??"",SendingFacility=x.SendingFacility??"",PatNum=x.PatNum??0,PatIDLab=x.PatIDLab??"",PatIDAlt=x.PatIDAlt??"",PatAge=x.PatAge??"",
				PatAccountNum=x.PatAccountNum??"",PatFasting=Parse<YN>(x.PatFasting,"PatFasting"),SpecimenID=x.SpecimenID??"",SpecimenIDFiller=x.SpecimenIDFiller??"",ObsTestID=x.ObsTestID??"",ObsTestDescript=x.ObsTestDescript??"",
				ObsTestLoinc=x.ObsTestLoinc??"",ObsTestLoincText=x.ObsTestLoincText??"",DateTimeCollected=PracticeClock.FromApi(x.DateTimeCollected),TotalVolume=x.TotalVolume??"",
				ActionCode=Parse<ResultAction>(x.ActionCode,"ActionCode"),ClinicalInfo=x.ClinicalInfo??"",DateTimeEntered=PracticeClock.FromApi(x.DateTimeEntered),OrderingProvNPI=x.OrderingProvNPI??"",
				OrderingProvLocalID=x.OrderingProvLocalID??"",OrderingProvLName=x.OrderingProvLName??"",OrderingProvFName=x.OrderingProvFName??"",SpecimenIDAlt=x.SpecimenIDAlt??"",
				DateTimeReported=PracticeClock.FromApi(x.DateTimeReported),ResultStatus=Parse<ResultStatus>(x.ResultStatus,"ResultStatus"),IsStatusMissing=string.IsNullOrEmpty(x.ResultStatus),ParentObsID=x.ParentObsID??"",
				ParentObsTestID=x.ParentObsTestID??"",NotePat=x.NotePat??"",NoteLab=x.NoteLab??"",FileName=x.FileName??"",OriginalPIDSegment=x.OriginalPIDSegment??"" };
		}

		private static DbMedLabResult ToResult(MedLabReportResult x) {
			return new DbMedLabResult { MedLabResultNum=x.MedLabResultNum,MedLabNum=x.MedLabNum??0,ObsID=x.ObsID??"",ObsText=x.ObsText??"",ObsLoinc=x.ObsLoinc??"",ObsLoincText=x.ObsLoincText??"",ObsIDSub=x.ObsIDSub??"",
				ObsValue=x.ObsValue??"",ObsSubType=Parse<DataSubtype>(x.ObsSubType,"ObsSubType"),ObsUnits=x.ObsUnits??"",ReferenceRange=x.ReferenceRange??"",AbnormalFlag=Parse<AbnormalFlag>(x.AbnormalFlag,"AbnormalFlag"),
				ResultStatus=Parse<ResultStatus>(x.ResultStatus,"ResultStatus"),IsStatusMissing=string.IsNullOrEmpty(x.ResultStatus),DateTimeObs=PracticeClock.FromApi(x.DateTimeObs),FacilityID=x.FacilityID??"",DocNum=x.DocNum??0,
				Note=x.Note??"" };
		}

		///<summary>A value that is not there is the first of the list, as from the database.</summary>
		private static T Parse<T>(string? value,string member) where T:struct,Enum {
			return string.IsNullOrEmpty(value) ? default(T) : Enum.TryParse(value,out T parsed) && Enum.IsDefined(parsed) ? parsed : throw MakeInvalid(member);
		}

		private static ApiException MakeInvalid(string what) => ApiRowValues.MakeInvalidAnswer(ApiOperations.GetMedLabReport.OperationId,what);
	}

	///<summary>One message of the laboratory, for the window that shows its text.</summary>
	public sealed class MedLabMessageShown {
		public string FileName { get; }
		public DateTime DateTimeModified { get; }
		public string Text { get; }
		///<summary>Instead of the text; "" when it is there.</summary>
		public string Reason { get; }

		private MedLabMessageShown(string fileName,DateTime dateTimeModified,string text,string reason) {
			FileName=fileName;
			DateTimeModified=dateTimeModified;
			Text=text;
			Reason=reason;
		}

		///<summary>The messages of these reports, each file once: one question for each. One that is not in the store any more, or that this user may not see, says so in its place; for anything else ApiException.</summary>
		public static List<MedLabMessageShown> ReadAll(List<DbMedLab> listMedLabs) {
			List<MedLabMessageShown> listMessages=new List<MedLabMessageShown>();
			foreach(DbMedLab medLab in listMedLabs.DistinctBy(x => x.FileName)) {
				try {
					MedLabMessage medLabMessage=SetupListCalls.Send<MedLabMessage>(new ApiCall(ApiOperations.GetMedLabMessage) { PathValues=SetupListCalls.Path("MedLabNum",medLab.MedLabNum) }).Value!;
					listMessages.Add(new MedLabMessageShown(medLab.FileName,PracticeClock.FromApi(medLabMessage.ModifiedAt),medLabMessage.Text,
						medLabMessage.IsLeftOut==true ? "The message isn't shown: it holds details that you have no permission to see." : ""));
				}
				catch(ApiException ex) when(ex.Status==404) {
					listMessages.Add(new MedLabMessageShown(medLab.FileName,DateTime.MinValue,"","The selected file could not be read."));
				}
			}
			return listMessages;
		}
	}
}
