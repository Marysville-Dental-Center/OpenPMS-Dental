// MA-ROUTE-PAT (docs/specs/api-patients.md, section 4.1): Edit Patient's save as one request (savePatientEdit): the patient's columns, the employer by name,
// the emergency contact, the EHR details, races, relationships, the scheduling restriction, the specialty, the opt-outs and what is copied to the family. Only
// what the window changed is sent. While the window reads the database itself, the parts are read again before the save, so what another computer changed in
// the same fields is refused, and in the others is kept.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	///<summary>What Edit Patient saves: each part as it is to be, beside the part as the window loaded it.</summary>
	public sealed class PatientEditRequest {
		public Patient Patient=null!;
		public Patient PatientOld=null!;
		///<summary>Its EmployerNum is not looked at: the employer is saved by its name.</summary>
		public string EmployerName="";
		public string EmployerNameOld="";
		public PatientNote PatientNote=null!;
		public PatientNote PatientNoteOld=null!;
		public EhrPatient EhrPatient=null!;
		public EhrPatient EhrPatientOld=null!;
		public List<string> ListRaces=new List<string>();
		public List<string> ListRacesOld=new List<string>();
		///<summary>The relationships of the whole family; a new one has no key.</summary>
		public List<Guardian> ListGuardians=new List<Guardian>();
		public List<Guardian> ListGuardiansOld=new List<Guardian>();
		public bool IsRestricted;
		public bool IsRestrictedOld;
		public long SpecialtyDefNum;
		public long SpecialtyDefNumOld;
		public bool IsTextOptOutAll;
		public bool IsTextOptOutAllOld;
		public bool IsEmailOptOutAll;
		public bool IsEmailOptOutAllOld;
		public PatientEditBoxes SameForFamily=new PatientEditBoxes();
		public bool IsNew;
		///<summary>Staff said to go on although a patient of this name exists.</summary>
		public bool IsDuplicateOk;
		///<summary>Staff said to delete the future appointments of a patient set to Deceased; the caller deletes them once the patient is saved.</summary>
		public bool IsDeletingFutureAppts;
		public bool IsSavedWithRequiredFieldsMissing;
		///<summary>READS-EDITPAT: the answer the window was filled from, which the first try is compared with and goes with. Null: the patient is read before the save.</summary>
		public PatientEditStored? Stored;
		///<summary>Set by the save: what became of the text that confirms that the patient's texts are off. Null when the API does not say.</summary>
		public PatientEditOptOutText? OptOutText;
		///<summary>PARITY-WEB: set by the save: whom "Same for family" left with an address of their own. Empty when there is nobody, or when the server doesn't say it.</summary>
		public List<long> ListPatNumsNotChanged=new List<long>();
		///<summary>What to say of them, with their names; "" for nobody.</summary>
		public string TextNotChanged="";
	}

	public static class PatientEditRouted {
		public const string CodeDuplicate="duplicate_patient";
		public const string CodeFutureAppointments="future_appointments";
		public const string CodeChartNumberTaken="chart_number_taken";
		public const string CodeChartNumberTooLarge="chart_number_too_large";
		private const string PATIENT="patient";
		private const int READS_MAX=3;
		private static readonly string[] _arrayNoteColumns=new[] { nameof(PatientNote.ICEName),nameof(PatientNote.ICEPhone),nameof(PatientNote.Pronoun),nameof(PatientNote.Consent) };

		///<summary>Saves it, or throws: ODException with the e-mail rule's message, ApiPreconditionFailedException with the names of the fields when another computer
		///changed what this window changed, or ApiException. funcAsk is asked the two questions of the API (CodeDuplicate, CodeFutureAppointments) that this request does
		///not answer yet, since something changed after the window asked; false saves nothing (ApiConfirmDeclinedException). Afterwards request.Patient has
		///the employer's number as stored. Returns the other patients whom a "same for family" box changed.</summary>
		public static List<long> Save(PatientEditRequest request,Func<ApiException,bool> funcAsk) {
			ApiSession apiSession=SetupListCalls.GetSession();
			Dictionary<string,long> dictPath=SetupListCalls.Path("PatNum",request.Patient.PatNum);
			for(int i=1;true;i++) {
				ApiKeptSave? apiKeptSave=apiSession.KeptSaves.Get(request.Patient);
				string signature=MakeBody(request,null).ToJsonString();
				if((apiKeptSave==null || apiKeptSave.Signature!=signature) && request.Stored!=null) {
					apiKeptSave=new ApiKeptSave(signature,request.Stored.ETag,MakeBody(request,request.Stored.Body));
				}
				else if(apiKeptSave==null || apiKeptSave.Signature!=signature) {
					ApiResponse<JsonObject> apiResponseRead=PatientCalls.Read(ApiOperations.GetPatientEdit,dictPath);
					apiKeptSave=new ApiKeptSave(signature,apiResponseRead.ETag,MakeBody(request,apiResponseRead.Value!));
				}
				//Else the same save again after an answer was lost, word for word and with its key.
				try {
					JsonObject jsonObject=PatientCalls.WithEmailRule(request.Patient.Email,request.Patient.PatNum,() => ApiKeptSaves.Send<JsonObject>(apiSession,request.Patient,
						apiKeptSave,new ApiCall(ApiOperations.SavePatientEdit) { PathValues=dictPath,Body=apiKeptSave.Body,IfMatch=apiKeptSave.ETag }).Value!);
					request.Patient.EmployerNum=SetupListsApi.GetLong((jsonObject["Patient"] as JsonObject)?[nameof(Patient.EmployerNum)]);
					List<long> listChanged=(jsonObject["MembersChanged"] as JsonArray??new JsonArray()).Select(x => SetupListsApi.GetLong(x)).ToList();
					request.OptOutText=ReadOptOutText(jsonObject);
					request.ListPatNumsNotChanged=ReadMembersNotChanged(jsonObject);
					request.TextNotChanged=GetTextNotChanged(request.ListPatNumsNotChanged);
					apiSession.KeptSaves.Forget(request.Patient);
					return listChanged;
				}
				catch(ApiPreconditionFailedException ex) {
					if(i>=READS_MAX) {
						throw new ApiPreconditionFailedException(ex.OperationId,ex.Code,ex.RequestId,PATIENT);
					}
					request.Stored=null;
					//Changed since it was read: read again, which tells whether it was something this window changed.
				}
				catch(ApiException ex) when((ex.Code==CodeDuplicate && !request.IsDuplicateOk) || (ex.Code==CodeFutureAppointments && !request.IsDeletingFutureAppts)) {
					if(!funcAsk(ex)) {
						throw new ApiConfirmDeclinedException(ex);
					}
					request.IsDuplicateOk|=ex.Code==CodeDuplicate;
					request.IsDeletingFutureAppts|=ex.Code==CodeFutureAppointments;
					i--;//an answer, not another try
				}
			}
		}

		///<summary>Never throws: the patient is saved. One that cannot be read counts as a state nobody knows, for which staff are told not to send another text.</summary>
		private static PatientEditOptOutText? ReadOptOutText(JsonObject jsonObjectAnswer) {
			try {
				return jsonObjectAnswer["OptOutText"]?.Deserialize<PatientEditOptOutText>(ApiJson.Options);
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException) {
				ApiLog.Write("savePatientEdit: OptOutText could not be read.");
				return new PatientEditOptOutText();
			}
		}

		///<summary>Never throws: the patient is saved. The members by their PatNum, also where each is an object that has it.</summary>
		private static List<long> ReadMembersNotChanged(JsonObject jsonObjectAnswer) {
			try {
				return (jsonObjectAnswer["MembersNotChanged"] as JsonArray??new JsonArray()).Select(x => SetupListsApi.GetLong(x is JsonObject jsonObject ? jsonObject["PatNum"] : x)).Where(x => x>0).Distinct().ToList();
			}
			catch(Exception ex) when(ex is FormatException || ex is InvalidOperationException) {
				ApiLog.Write("savePatientEdit: MembersNotChanged could not be read.");
				return new List<long>();
			}
		}

		///<summary>What is said after the save; "" when nobody kept an address. The names are read now; when they can't be, it says so without a number.</summary>
		private static string GetTextNotChanged(IReadOnlyList<long> listPatNums) {
			if(listPatNums.Count==0) {
				return "";
			}
			try {
				List<string> listNames=Patients.GetLimForPats(listPatNums.ToList()).Select(x => x.GetNameLF()).Where(x => x!="").OrderBy(x => x).ToList();
				if(listNames.Count>0) {
					return Lans.g("FormPatientEdit","These family members kept their own address:")+"\r\n\r\n"+string.Join("\r\n",listNames);
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//the patient is saved
				ApiLog.Write("savePatientEdit: the names of MembersNotChanged were not read: "+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
			}
			return Lans.g("FormPatientEdit","Some family members kept their own address.");
		}

		///<summary>The parts that changed. jsonObjectStored is what getPatientEdit answered: a part someone else changed meanwhile is refused when this window
		///changed it too. Null: the request alone, to know the same save again.</summary>
		private static JsonObject MakeBody(PatientEditRequest request,JsonObject? jsonObjectStored) {
			JsonObject jsonObjectBody=new JsonObject();
			List<string> listElsewhere=new List<string>();
			void AddRow(string part,ApiRowTable apiRowTable,TableBase rowNew,TableBase rowOld,Func<ApiRowField,bool> funcIsOfWindow) {
				List<ApiRowField> listChanged=PatientCalls.GetChanged(apiRowTable,rowNew,rowOld).FindAll(x => funcIsOfWindow(x));
				if(jsonObjectStored!=null) {
					listChanged=PatientCalls.GetToSend(apiRowTable,rowNew,rowOld,listChanged,GetPart(jsonObjectStored,part),ApiOperations.GetPatientEdit.OperationId,PATIENT,
						ApiOperations.SavePatientEdit);
				}
				if(listChanged.Count>0) {
					jsonObjectBody[part]=PatientCalls.ToBody(apiRowTable,rowNew,listChanged);
				}
			}
			//wanted, loaded: what the window has and had. Not sent when it is stored already.
			void AddPart(string part,JsonNode? wanted,JsonNode? loaded,string words) {
				if(IsSame(wanted,loaded)) {
					return;
				}
				if(jsonObjectStored!=null) {
					if(!jsonObjectStored.TryGetPropertyValue(part,out JsonNode? stored)) {
						throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetPatientEdit.OperationId,part);
					}
					stored=part=="Guardians" ? WithoutNames(stored) : stored;
					if(IsSame(wanted,stored)) {
						return;
					}
					if(!IsSame(loaded,stored)) {
						listElsewhere.Add(words);
					}
				}
				jsonObjectBody[part]=wanted?.DeepClone();
			}
			//The employer by its name, and the family by its moves.
			Patient patient=request.Patient.Copy();
			patient.EmployerNum=request.PatientOld.EmployerNum;
			AddRow("Patient",ApiRowTables.Get<Patient>(),patient,request.PatientOld,x => true);
			AddRow("Note",ApiRowTables.Get<PatientNote>(),request.PatientNote,request.PatientNoteOld,x => _arrayNoteColumns.Contains(x.Column.Name));
			AddRow("EhrPatient",ApiRowTables.Get<EhrPatient>(),request.EhrPatient,request.EhrPatientOld,x => x.Column.Name!=nameof(EhrPatient.VacShareOk));
			AddPart("EmployerName",request.EmployerName,request.EmployerNameOld,"employer");
			AddPart("Races",ToJson(request.ListRaces),ToJson(request.ListRacesOld),"races");
			AddPart("Guardians",ToJson(request.ListGuardians),ToJson(request.ListGuardiansOld),"relationships");
			AddPart("IsApptScheduleRestricted",request.IsRestricted,request.IsRestrictedOld,"scheduling restriction");
			AddPart("SpecialtyDefNum",SetupListsApi.Key(request.SpecialtyDefNum),SetupListsApi.Key(request.SpecialtyDefNumOld),"specialty");
			AddOptOuts(request,jsonObjectStored,jsonObjectBody);
			if(listElsewhere.Count>0) {
				throw PatientCalls.MakeChangedElsewhere(ApiOperations.SavePatientEdit,PATIENT,listElsewhere);
			}
			JsonObject jsonObjectSame=SetupListCalls.ToBody(request.SameForFamily);
			foreach(string box in jsonObjectSame.Where(x => (bool?)x.Value!=true).Select(x => x.Key).ToList()) {
				jsonObjectSame.Remove(box);
			}
			if(jsonObjectSame.Count>0) {
				jsonObjectBody["SameForFamily"]=jsonObjectSame;
			}
			foreach((string name,bool isSet) in new[] { ("IsNew",request.IsNew),("DuplicateOk",request.IsDuplicateOk),("DeleteFutureAppointments",request.IsDeletingFutureAppts),
				("SavedWithRequiredFieldsMissing",request.IsSavedWithRequiredFieldsMissing) })
			{
				if(isSet) {
					jsonObjectBody[name]=true;
				}
			}
			return jsonObjectBody;
		}

		///<summary>The box opts out of all of a mode or of none (CommOptOutEdit): a mode left alone keeps the kinds it has.</summary>
		private static void AddOptOuts(PatientEditRequest request,JsonObject? jsonObjectStored,JsonObject jsonObjectBody) {
			JsonObject jsonObjectOptOuts=new JsonObject();
			void AddMode(string mode,bool isAll,bool isAllOld) {
				if(isAll==isAllOld) {
					return;
				}
				if(jsonObjectStored!=null) {
					bool isAllStored=(GetPart(jsonObjectStored,"CommOptOuts")[mode] as JsonArray??new JsonArray()).Any(x => (string?)x==nameof(CommOptOutType.All));
					if(isAllStored==isAll) {
						return;
					}
				}
				jsonObjectOptOuts[mode]=isAll ? new JsonArray(nameof(CommOptOutType.All)) : new JsonArray();
			}
			AddMode("Text",request.IsTextOptOutAll,request.IsTextOptOutAllOld);
			AddMode("Email",request.IsEmailOptOutAll,request.IsEmailOptOutAllOld);
			if(jsonObjectOptOuts.Count>0) {
				jsonObjectBody["CommOptOuts"]=jsonObjectOptOuts;
			}
		}

		private static JsonObject GetPart(JsonObject jsonObjectStored,string part) {
			return jsonObjectStored[part] as JsonObject??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetPatientEdit.OperationId,part);
		}

		private static JsonArray ToJson(IEnumerable<string> enumerableCodes) {
			return new JsonArray(enumerableCodes.Distinct().OrderBy(x => x,StringComparer.Ordinal).Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
		}

		private static JsonArray ToJson(IEnumerable<Guardian> enumerableGuardians) {
			return new JsonArray(enumerableGuardians.OrderBy(x => x.GuardianNum).Select(x => {
				JsonObject jsonObject=new JsonObject { [nameof(Guardian.PatNumChild)]=x.PatNumChild,[nameof(Guardian.PatNumGuardian)]=x.PatNumGuardian,
					[nameof(Guardian.Relationship)]=x.Relationship.ToString(),[nameof(Guardian.IsGuardian)]=x.IsGuardian };
				if(x.GuardianNum!=0) {
					jsonObject[nameof(Guardian.GuardianNum)]=x.GuardianNum;
				}
				return (JsonNode?)jsonObject;
			}).ToArray());
		}

		///<summary>The relationships of an answer with the fields the program sends.</summary>
		private static JsonNode? WithoutNames(JsonNode? jsonNode) {
			return jsonNode is JsonArray jsonArray ? ToJson(jsonArray.Select(x => (Guardian)ApiRowValues.FromJson(ApiRowTables.Get<Guardian>(),x!.AsObject(),
				ApiOperations.GetPatientEdit.OperationId))) : jsonNode;
		}

		///<summary>Whether two parts say the same. The codes of the races count in any order.</summary>
		private static bool IsSame(JsonNode? jsonNode1,JsonNode? jsonNode2) {
			return SetupListsApi.Holds(jsonNode1,jsonNode2) && SetupListsApi.Holds(jsonNode2,jsonNode1);
		}
	}
}
