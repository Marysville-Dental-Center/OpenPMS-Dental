// READS-EDITPAT (docs/port-notes/READS-EDITPAT.md; docs/specs/api-reads.md, section 15): everything Edit Patient opens with, in one piece: from the database as before, or from one answer (getPatientEdit).
// The window fills its fields from it by the same code either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbEhrPatient=OpenPmsDentalBusiness.EhrPatient;
using DbFamily=OpenPmsDentalBusiness.Family;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbPatientNote=OpenPmsDentalBusiness.PatientNote;
using DbSameForFamily=OpenPmsDentalBusiness.PatientEditSameForFamily;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	///<summary>What the window shows of one patient, as it was when it opened.</summary>
	public sealed class PatientEditParts {
		public DbPatient Patient { get; private set; }=null!;
		public DbFamily Family { get; private set; }=null!;
		public DbPatientNote PatientNote { get; private set; }=null!;
		public DbEhrPatient EhrPatient { get; private set; }=null!;
		public string EmployerName { get; private set; }="";
		///<summary>Of every member of the family.</summary>
		public List<Guardian> ListGuardians { get; private set; }=new List<Guardian>();
		public List<PatientRace> ListRaces { get; private set; }=new List<PatientRace>();
		public bool IsRestricted { get; private set; }
		///<summary>Null: none. Its number is only there when it was read from the database, where the save needs it.</summary>
		public DefLink? DefLinkSpecialty { get; private set; }
		public CommOptOutEdit CommOptOutEdit { get; private set; }=null!;
		public DbSameForFamily SameForFamily { get; private set; }=null!;
		///<summary>Last name first, "" without one.</summary>
		public string ResponsPartyName { get; private set; }="";
		public List<RefAttach> ListRefAttaches { get; private set; }=new List<RefAttach>();
		public string AgeText { get; private set; }="";
		///<summary>There is a birth date, which this user may not see: it is not here, whatever the settings on this computer say.</summary>
		public bool IsBirthdateLeftOut { get; private set; }
		///<summary>The number here is a mask, which is never compared with what is typed and never saved.</summary>
		public bool IsSsnMasked { get; private set; }
		///<summary>For the save: the answer that all this was made of. Null when it was read from the database.</summary>
		public PatientEditStored? Stored { get; private set; }

		private PatientEditParts() {
		}

		///<summary>As the window always read it. patient and family are the opener's.</summary>
		public static PatientEditParts FromDatabase(DbPatient patient,DbFamily family) {
			PatientEditParts patientEditParts=new PatientEditParts {
				Patient=patient,Family=family,
				PatientNote=PatientNotes.Refresh(patient.PatNum,patient.Guarantor),
				SameForFamily=new DbSameForFamily(patient,family),
				IsRestricted=PatRestrictions.IsRestricted(patient.PatNum,PatRestrict.ApptSchedule),
				EhrPatient=EhrPatients.Refresh(patient.PatNum),
				ListGuardians=family.ListPats.SelectMany(x => Guardians.Refresh(x.PatNum)).ToList(),
				AgeText=PatientLogic.DateToAgeString(patient.Birthdate,patient.DateTimeDeceased),
				EmployerName=Employers.GetName(patient.EmployerNum),
				ListRaces=PatientRaces.GetForPatient(patient.PatNum),
				CommOptOutEdit=CommOptOutEdit.Load(patient.PatNum),
				ListRefAttaches=RefAttaches.Refresh(patient.PatNum),
				DefLinkSpecialty=DefLinks.GetOneByFKey(patient.PatNum,DefLinkType.Patient),
			};
			if(patient.ResponsParty!=0) {
				patientEditParts.ResponsPartyName=Patients.GetLim(patient.ResponsParty).GetNameLF();
			}
			return patientEditParts;
		}

		///<summary>Throws ApiException (invalid_answer) when a part is missing or cannot be read.</summary>
		public static PatientEditParts FromAnswer(long patNum,JsonObject jsonObject,string eTag) {
			string operationId=ApiOperations.GetPatientEdit.OperationId;
			if(eTag=="") {
				throw ApiRowValues.MakeInvalidAnswer(operationId,"its ETag");
			}
			JsonNode GetPart(string part) {
				return jsonObject[part]??throw ApiRowValues.MakeInvalidAnswer(operationId,part);//missing is not empty
			}
			List<PatientMemberFacts> listFacts=FamilyAnswers.ReadPart<List<PatientMemberFacts>>(jsonObject["MemberFacts"],operationId,"MemberFacts");
			PatientEditParts patientEditParts=new PatientEditParts {
				Stored=new PatientEditStored(jsonObject,eTag),
				Family=FamilyAnswers.ReadFamily(jsonObject,listFacts,operationId),
			};
			patientEditParts.Family.SetPatientsOther(FamilyAnswers.ReadPart<List<PatientNames>>(jsonObject["OtherPatients"],operationId,"OtherPatients")
				.Select(x => new DbPatient { PatNum=x.PatNum,LName=x.LName,FName=x.FName,MiddleI=x.MiddleI,Preferred=x.Preferred }).ToList());
			DbPatient patient=ReadPatient(patNum,jsonObject,operationId);
			DbPatient patientOfFamily=patientEditParts.Family.GetPatient(patNum)??throw ApiRowValues.MakeInvalidAnswer(operationId,"the patient");
			patient.Specialty=patientOfFamily.Specialty;
			PatientMemberFacts patientMemberFacts=listFacts.First(x => x.PatNum==patNum);
			patientEditParts.IsBirthdateLeftOut=patient.IsColumnNotKnown(nameof(DbPatient.Birthdate)) && patientMemberFacts.AgeYears!=null;
			PatientEditReads.TakeAge(patient,patientMemberFacts.AgeYears);
			if(patientEditParts.IsBirthdateLeftOut) {
				patientEditParts.AgeText=PatientLogic.GetAgeText(patientMemberFacts.AgeYears!.Value,patientMemberFacts.AgeMonths??0);
			}
			else {
				patientEditParts.AgeText=PatientLogic.DateToAgeString(patient.Birthdate,patient.DateTimeDeceased);
			}
			patientEditParts.IsSsnMasked=PatientCalls.IsSsnMask(patient.SsnShown);
			patientEditParts.Patient=patient;
			patientEditParts.PatientNote=new DbPatientNote { PatNum=patNum,FamFinancial="",ApptPhone="",Medical="",Service="",MedicalComp="",Treatment="" };
			ApiRowValues.Fill(patientEditParts.PatientNote,GetPart("Note").AsObject(),operationId,nameof(DbPatientNote.ICEName),nameof(DbPatientNote.ICEPhone),nameof(DbPatientNote.Pronoun),
				nameof(DbPatientNote.Consent));
			patientEditParts.EhrPatient=new DbEhrPatient { PatNum=patNum };
			ApiRowValues.Fill(patientEditParts.EhrPatient,GetPart("EhrPatient").AsObject(),operationId,nameof(DbEhrPatient.MotherMaidenFname),nameof(DbEhrPatient.MotherMaidenLname),
				nameof(DbEhrPatient.MedicaidState),nameof(DbEhrPatient.SexualOrientation),nameof(DbEhrPatient.SexualOrientationNote),nameof(DbEhrPatient.GenderIdentity),
				nameof(DbEhrPatient.GenderIdentityNote),nameof(DbEhrPatient.DischargeDate));
			patientEditParts.EmployerName=GetPart("EmployerName").GetValue<string>();
			patientEditParts.ListGuardians=((JsonArray)GetPart("Guardians")).Select(x => (Guardian)ApiRowValues.FromJson(ApiRowTables.Get<Guardian>(),x!.AsObject(),operationId)).ToList();
			patientEditParts.ListRaces=ReadRaces(patNum,GetPart("Races"),jsonObject["RaceNames"],operationId);
			patientEditParts.IsRestricted=GetPart("IsApptScheduleRestricted").GetValue<bool>();
			if(!jsonObject.TryGetPropertyValue("SpecialtyDefNum",out JsonNode? jsonNodeSpecialty)) {
				throw ApiRowValues.MakeInvalidAnswer(operationId,"SpecialtyDefNum");
			}
			if(SetupListsApi.GetLong(jsonNodeSpecialty)!=0) {
				patientEditParts.DefLinkSpecialty=new DefLink { FKey=patNum,LinkType=DefLinkType.Patient,DefNum=SetupListsApi.GetLong(jsonNodeSpecialty) };
			}
			bool IsAll(string mode) {
				return (GetPart("CommOptOuts")[mode] as JsonArray??new JsonArray()).Any(x => (string?)x==nameof(CommOptOutType.All));
			}
			patientEditParts.CommOptOutEdit=CommOptOutEdit.Of(patNum,IsAll("Text"),IsAll("Email"));
			patientEditParts.SameForFamily=ReadSameForFamily(GetPart("SameForFamily").AsObject());
			if(patient.ResponsParty!=0) {
				patientEditParts.ResponsPartyName=patientEditParts.Family.GetNameInFamLF(patient.ResponsParty);
			}
			patientEditParts.ListRefAttaches=ReadRefAttaches(jsonObject,operationId);
			return patientEditParts;
		}

		private static List<RefAttach> ReadRefAttaches(JsonObject jsonObject,string operationId) {
			return FamilyAnswers.ReadRows<RefAttach>(jsonObject["RefAttaches"]??throw ApiRowValues.MakeInvalidAnswer(operationId,"RefAttaches"),operationId);
		}

		///<summary>The part Patient has what the window shows and saves; what else the program's row has (balances, the appointment note) comes from the family.</summary>
		private static DbPatient ReadPatient(long patNum,JsonObject jsonObject,string operationId) {
			JsonObject jsonObjectPart=jsonObject["Patient"] as JsonObject??throw ApiRowValues.MakeInvalidAnswer(operationId,"Patient");
			JsonObject jsonObjectMember=(jsonObject["Family"]!["Members"] as JsonArray)!.OfType<JsonObject>().FirstOrDefault(x => SetupListsApi.GetLong(x["PatNum"])==patNum)
				??throw ApiRowValues.MakeInvalidAnswer(operationId,"the patient");
			JsonObject jsonObjectWhole=jsonObjectPart.DeepClone().AsObject();
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectMember) {
				if(jsonObjectWhole.ContainsKey(keyValuePair.Key)) {
					continue;
				}
				if(_arrayColumnsShown.Contains(keyValuePair.Key,StringComparer.Ordinal)) {
					throw ApiRowValues.MakeInvalidAnswer(operationId,keyValuePair.Key);
				}
				if(keyValuePair.Key!=nameof(DbPatient.Birthdate)) {//left out of the part: not known, whatever the other has
					jsonObjectWhole[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
			}
			return FamilyAnswers.ReadRow<DbPatient>(jsonObjectWhole,operationId)!;
		}

		///<summary>What the window has a field for, but for the birth date, which may be left out.</summary>
		private static readonly string[] _arrayColumnsShown=new[] {
			nameof(DbPatient.LName),nameof(DbPatient.FName),nameof(DbPatient.MiddleI),nameof(DbPatient.Preferred),nameof(DbPatient.Title),nameof(DbPatient.Salutation),nameof(DbPatient.PatStatus),
			nameof(DbPatient.Gender),nameof(DbPatient.Position),nameof(DbPatient.DateTimeDeceased),nameof(DbPatient.SSN),nameof(DbPatient.MedicaidID),nameof(DbPatient.HmPhone),nameof(DbPatient.WkPhone),
			nameof(DbPatient.WirelessPhone),nameof(DbPatient.TxtMsgOk),nameof(DbPatient.Email),nameof(DbPatient.ChartNumber),nameof(DbPatient.SchoolName),nameof(DbPatient.StudentStatus),
			nameof(DbPatient.Address),nameof(DbPatient.Address2),nameof(DbPatient.City),nameof(DbPatient.State),nameof(DbPatient.Zip),nameof(DbPatient.Country),nameof(DbPatient.CreditType),
			nameof(DbPatient.HasSuperBilling),nameof(DbPatient.EmployerNum),nameof(DbPatient.Language),nameof(DbPatient.AddrNote),nameof(DbPatient.DateFirstVisit),nameof(DbPatient.AskToArriveEarly),
			nameof(DbPatient.PriProv),nameof(DbPatient.SecProv),nameof(DbPatient.FeeSched),nameof(DbPatient.BillingType),nameof(DbPatient.ClinicNum),nameof(DbPatient.County),nameof(DbPatient.SiteNum),
			nameof(DbPatient.GradeLevel),nameof(DbPatient.Urgency),nameof(DbPatient.ResponsParty),nameof(DbPatient.TrophyFolder),nameof(DbPatient.PreferContactMethod),
			nameof(DbPatient.PreferConfirmMethod),nameof(DbPatient.PreferRecallMethod),nameof(DbPatient.AdmitDate),nameof(DbPatient.Ward),nameof(DbPatient.CanadianEligibilityCode),
			nameof(DbPatient.Guarantor),nameof(DbPatient.SuperFamily),nameof(DbPatient.HasSignedTil),
		};

		///<summary>The names come with the codes, as the list of all codes is long and nothing else of the program shows it.</summary>
		private static List<PatientRace> ReadRaces(long patNum,JsonNode jsonNodeCodes,JsonNode? jsonNodeNames,string operationId) {
			JsonArray jsonArrayNames=jsonNodeNames as JsonArray??throw ApiRowValues.MakeInvalidAnswer(operationId,"RaceNames");
			List<PatientRace> listPatientRaces=new List<PatientRace>();
			foreach(string code in ((JsonArray)jsonNodeCodes).Select(x => x!.GetValue<string>())) {
				JsonObject jsonObjectName=jsonArrayNames.OfType<JsonObject>().FirstOrDefault(x => (string?)x["CdcrecCode"]==code)??throw ApiRowValues.MakeInvalidAnswer(operationId,"RaceNames");
				PatientRace patientRace=new PatientRace(patNum,code) { Description=(string?)jsonObjectName["Description"]??"",HeirarchicalCode=(string?)jsonObjectName["HeirarchicalCode"]??"" };
				PatientRaces.SetNames(patientRace,patientRace.Description,patientRace.HeirarchicalCode.StartsWith("E",StringComparison.OrdinalIgnoreCase),patientRace.HeirarchicalCode);
				listPatientRaces.Add(patientRace);
			}
			return listPatientRaces;
		}

		private static DbSameForFamily ReadSameForFamily(JsonObject jsonObject) {
			PatientEditWindowSameForFamily patientEditBoxes=FamilyAnswers.ReadPart<PatientEditWindowSameForFamily>(jsonObject,ApiOperations.GetPatientEdit.OperationId,"SameForFamily");
			bool Get(bool? isChecked,string box) {
				return isChecked??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetPatientEdit.OperationId,box);
			}
			return new DbSameForFamily {
				AddressSameForFamily=Get(patientEditBoxes.Address,"Address"),
				BillingProviderSameForFamily=Get(patientEditBoxes.BillingAndProviders,"BillingAndProviders"),
				AddrPhoneNotesSameForFamily=Get(patientEditBoxes.Notes,"Notes"),
				EmailPhoneSameForFamily=Get(patientEditBoxes.Phones,"Phones"),
				ArriveEarlySameForFamily=Get(patientEditBoxes.ArriveEarly,"ArriveEarly"),
				AddressSameForSuperFamilyVisible=patientEditBoxes.AddressSuperFamily!=null,//only the head of a super family whose addresses are kept alike has the box
				AddressSameForSuperFamily=patientEditBoxes.AddressSuperFamily==true,
			};
		}
	}

	///<summary>An answer of getPatientEdit, and the ETag that a save of it goes with.</summary>
	public sealed class PatientEditStored {
		public JsonObject Body { get; }
		public string ETag { get; }

		public PatientEditStored(JsonObject body,string eTag) {
			Body=body;
			ETag=eTag;
		}
	}

	public static class PatientEditReads {
		///<summary>Whether Edit Patient and the referral windows read through the API, answered without the API. Only together with the saves: what the window has to compare and to send is then not
		///all on this computer.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Patients) && !PatientCalls.IsDirect();
		}

		///<summary>Throws ApiException.</summary>
		public static async Task<PatientEditParts> ReadAsync(long patNum,CancellationToken cancellationToken) {
			ApiResponse<JsonObject> apiResponse=await SetupListCalls.GetSession().SendAsync<JsonObject>(new ApiCall(ApiOperations.GetPatientEdit) { PathValues=SetupListCalls.Path("PatNum",patNum),
				CancellationToken=cancellationToken }).ConfigureAwait(false);
			return PatientEditParts.FromAnswer(patNum,apiResponse.Value!,apiResponse.ETag);
		}

		///<summary>One more than the highest that has digits only. Nothing is kept for this window: the save refuses one that somebody else has by then. ApiException chart_number_too_large when the highest
		///is too large for another one.</summary>
		public static async Task<string> ReadNextChartNumberAsync(CancellationToken cancellationToken) {
			ApiResponse<JsonObject> apiResponse=await SetupListCalls.GetSession().SendAsync<JsonObject>(new ApiCall(ApiOperations.GetNextChartNumber) { CancellationToken=cancellationToken })
				.ConfigureAwait(false);
			return (string?)apiResponse.Value![nameof(DbPatient.ChartNumber)]??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetNextChartNumber.OperationId,nameof(DbPatient.ChartNumber));
		}

		///<summary>As Appointments.GetFutureSchedApts, for the appointments of a patient who died that are deleted after the save.</summary>
		public static List<Appointment> GetFutureSchedApts(long patNum) {
			DateTime dateTimeNow=PracticeClock.GetNow();
			return ApiRows.List<Appointment>(new AppointmentFilter { PatNum=patNum,AptStatus=ApptStatus.Scheduled,DateStart=dateTimeNow }).FindAll(x => x.AptDateTime>dateTimeNow);
		}

		///<summary>The patient's birth date came by itself, for a user who asked to see it.</summary>
		public static void TellBirthdate(DbPatient patient,DateTime birthdate) {
			patient.Birthdate=birthdate;
			patient.SetColumnsKnown(nameof(DbPatient.Birthdate));//the others stay as they are: a masked Social Security number is not told with it
		}

		///<summary>The patient's Social Security number came by itself, for a user who asked to see it. It is known from then on, also when it is cleared afterwards: without that a save would take the empty box for a
		///number that this computer never had, and leave it out.</summary>
		public static void TellSsn(DbPatient patient,string ssn) {
			patient.SSN=ssn;
			patient.SetColumnsKnown(nameof(DbPatient.SSN));
		}

		///<summary>The age that an answer tells beside a patient's row. A row without the birth date and without an age is of somebody who has no birth date: that is known then.</summary>
		public static void TakeAge(DbPatient patient,int? ageYears) {
			if(!patient.IsBirthdateTold && ageYears==null) {
				TellBirthdate(patient,DateTime.MinValue);
			}
			if(!patient.IsBirthdateTold || patient.Birthdate.Year<1880) {
				patient.AgeTold=ageYears;
			}
		}
	}
}
