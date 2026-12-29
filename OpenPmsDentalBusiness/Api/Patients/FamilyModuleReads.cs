// READS-S3 (docs/specs/api-reads.md, section 15; docs/port-notes/READS-S3.md): everything the Family module shows of a patient from getFamilyModule, in one answer. The answer has facts; here it is made into the
// rows that FamilyModules.GetLoadData reads from the database, so that the module draws the same either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using DbCarrier=OpenPmsDentalBusiness.Carrier;
using DbDocument=OpenPmsDentalBusiness.Document;
using DbEmployer=OpenPmsDentalBusiness.Employer;
using DbFamily=OpenPmsDentalBusiness.Family;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	///<summary>What an answer has beside the family. The names are the specification's.</summary>
	[Flags]
	public enum FamilyModuleParts {
		None=0,
		PatientNote=1,
		///<summary>The patient's own coverage.</summary>
		Insurance=2,
		Benefits=4,
		InsHistory=8,
		InsPendings=16,
		DiscountPlan=32,
		Recalls=64,
		PatFields=128,
		Referrals=256,
		Guardians=512,
		PatRestrictions=1024,
		PayorType=2048,
		ResponsParty=4096,
		Discharge=8192,
		Picture=16384,
		SuperFamily=32768,
		Clones=65536,
		PopUps=131072,
	}

	///<summary>The question for one patient. Two are equal when they ask the same.</summary>
	public sealed class FamilyModuleQuestion:IApiScreenAsked,IEquatable<FamilyModuleQuestion> {
		public long PatNum { get; }
		public FamilyModuleParts Parts { get; }

		public FamilyModuleQuestion(long patNum,FamilyModuleParts parts) {
			PatNum=patNum;
			Parts=parts;
		}

		///<summary>What the module shows as the practice has set it up: its display fields and preferences.</summary>
		public static FamilyModuleParts GetPartsShown() {
			FamilyModuleParts parts=FamilyModuleParts.PatientNote|FamilyModuleParts.Recalls|FamilyModuleParts.PatFields|FamilyModuleParts.PopUps;
			if(!PrefC.GetBool(PrefName.EasyHideInsurance)) {
				parts|=FamilyModuleParts.InsHistory|FamilyModuleParts.InsPendings;
			}
			//Also when the insurance is not shown: a discount plan ends with insurance, and the dashboard shows both.
			parts|=FamilyModuleParts.Insurance|FamilyModuleParts.Benefits|FamilyModuleParts.DiscountPlan;
			if(PrefC.AtoZfolderUsed!=DataStorageType.InDatabase) {
				parts|=FamilyModuleParts.Picture;
			}
			if(PrefC.GetBool(PrefName.ShowFeatureSuperfamilies)) {
				parts|=FamilyModuleParts.SuperFamily;
			}
			if(PrefC.GetBool(PrefName.ShowFeaturePatientClone)) {
				parts|=FamilyModuleParts.Clones;
			}
			foreach(DisplayField displayField in DisplayFields.GetForCategory(DisplayFieldCategory.PatientInformation)) {
				parts|=displayField.InternalName switch {
					"DischargeDate" => FamilyModuleParts.Discharge,
					"Guardians" => FamilyModuleParts.Guardians,
					"Pat Restrictions" => FamilyModuleParts.PatRestrictions,
					"Payor Types" => FamilyModuleParts.PayorType,
					"Referrals" => FamilyModuleParts.Referrals,
					"ResponsParty" => FamilyModuleParts.ResponsParty,
					_ => FamilyModuleParts.None,
				};
			}
			return parts;
		}

		public bool Has(FamilyModuleParts familyModuleParts) {
			return (Parts & familyModuleParts)==familyModuleParts;
		}

		private string GetPartsText() {
			return string.Join(",",Enum.GetValues<FamilyModuleParts>().Where(x => x!=FamilyModuleParts.None && Has(x)));
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetFamilyModule) { PathValues=new Dictionary<string,long> { [nameof(PatNum)]=PatNum },
				Query=new[] { KeyValuePair.Create(nameof(Parts),GetPartsText()) } };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope(patNums:new[] { PatNum }).WithRequest(new[] { nameof(Parts) },funcIsPreferenceOn:x => PrefC.GetBool(Enum.Parse<PrefName>(x)),key:PatNum);
		}

		public bool Equals(FamilyModuleQuestion? other) {
			return other!=null && PatNum==other.PatNum && Parts==other.Parts;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as FamilyModuleQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(PatNum,Parts);
		}
	}

	///<summary>An answer, made into the module's rows off the window's thread.</summary>
	public sealed class FamilyModuleData {
		private static readonly string _operationId=ApiOperations.GetFamilyModule.OperationId;
		public FamilyModuleQuestion Question { get; }
		///<summary>A part that was not asked for is empty, as the database's own reading leaves it.</summary>
		public FamilyModules.LoadData LoadData { get; }
		///<summary>To show when the patient is opened.</summary>
		public IReadOnlyList<Popup> ListPopups { get; }
		///<summary>The subscriptions of the patient's coverage whose plan is gone: the coverage is not in the answer, and they are to be repaired.</summary>
		public IReadOnlyList<long> ListInsSubNumsToRepair { get; }

		///<summary>Throws ApiException when a part that was asked for is missing or cannot be read.</summary>
		public FamilyModuleData(FamilyModuleQuestion familyModuleQuestion,JsonObject jsonObject) {
			Question=familyModuleQuestion;
			FamilyModule familyModule=ReadFacts(jsonObject);
			void CheckPart(FamilyModuleParts part,string name,bool isNullAllowed=false) {
				if(familyModuleQuestion.Has(part) && (isNullAllowed ? !jsonObject.ContainsKey(name) : jsonObject[name]==null)) {
					throw ApiRowValues.MakeInvalidAnswer(_operationId,name);//missing is not empty
				}
			}
			CheckPart(FamilyModuleParts.PatientNote,nameof(FamilyModule.PatientNote));
			CheckPart(FamilyModuleParts.Insurance,nameof(FamilyModule.Insurance));
			CheckPart(FamilyModuleParts.Benefits,nameof(FamilyModule.Benefits));
			CheckPart(FamilyModuleParts.InsHistory,nameof(FamilyModule.InsHistory));
			CheckPart(FamilyModuleParts.InsPendings,nameof(FamilyModule.InsPendings));
			CheckPart(FamilyModuleParts.DiscountPlan,nameof(FamilyModule.DiscountPlanSub),isNullAllowed:true);
			CheckPart(FamilyModuleParts.Recalls,nameof(FamilyModule.Recalls));
			CheckPart(FamilyModuleParts.PatFields,nameof(FamilyModule.PatFields));
			CheckPart(FamilyModuleParts.Referrals,nameof(FamilyModule.RefAttaches));
			CheckPart(FamilyModuleParts.Guardians,nameof(FamilyModule.Guardians));
			CheckPart(FamilyModuleParts.PatRestrictions,nameof(FamilyModule.PatRestrictions));
			CheckPart(FamilyModuleParts.PayorType,nameof(FamilyModule.PayorType),isNullAllowed:true);
			CheckPart(FamilyModuleParts.Discharge,nameof(FamilyModule.DischargeDate),isNullAllowed:true);
			CheckPart(FamilyModuleParts.Picture,nameof(FamilyModule.Picture),isNullAllowed:true);
			CheckPart(FamilyModuleParts.SuperFamily,nameof(FamilyModule.SuperFamilyMembers));
			CheckPart(FamilyModuleParts.Clones,nameof(FamilyModule.Clones));
			CheckPart(FamilyModuleParts.PopUps,nameof(FamilyModule.PopUps));
			ListPopups=ReadRows<Popup>(jsonObject["PopUps"]);
			ListInsSubNumsToRepair=(familyModule.InvalidPatPlans??new List<PatPlanInvalid>()).Where(x => x.PatNum==familyModuleQuestion.PatNum && !x.IsSubscriptionGone).Select(x => x.InsSubNum)
				.Distinct().ToList();
			LoadData=new FamilyModules.LoadData();
			FillFamily(familyModule,jsonObject);
			FillInsurance(familyModule,jsonObject);
			FillSuperFamily(familyModule);
			FillClones(familyModule);
			LoadData.PatNote=ReadRow<PatientNote>(jsonObject["PatientNote"]);
			LoadData.ListRecalls=(familyModule.Recalls??new List<Recall>()).Select(ApiRecalls.ToDb).ToList();
			LoadData.ArrPatFields=ReadRows<PatField>(jsonObject["PatFields"]).ToArray();
			LoadData.ListRefAttaches=ReadRows<RefAttach>(jsonObject["RefAttaches"]);
			LoadData.ListGuardians=ReadRows<Guardian>(jsonObject["Guardians"]);
			LoadData.ListPatRestricts=ReadRows<PatRestriction>(jsonObject["PatRestrictions"]);
			LoadData.PayorTypeDesc=PayorTypes.GetDescription(ReadRow<PayorType>(jsonObject["PayorType"]));
			LoadData.DischargeDate=familyModule.DischargeDate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
			LoadData.PatPict=MakePicture(familyModule.Picture);
			LoadData.HasPatPict=LoadData.PatPict==null ? YN.No : YN.Yes;
		}

		private static FamilyModule ReadFacts(JsonObject jsonObject) {
			try {
				return jsonObject.Deserialize<FamilyModule>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,"a part");//the reason could quote a value
			}
		}

		private static T? ReadRow<T>(JsonNode? jsonNode) where T:TableBase {
			return jsonNode==null ? null
				: (T)ApiRowValues.FromRead(ApiRowTables.Get<T>(),(jsonNode as JsonObject)??throw ApiRowValues.MakeInvalidAnswer(_operationId,"a row"),_operationId);
		}

		private static List<T> ReadRows<T>(JsonNode? jsonNode) where T:TableBase {
			return jsonNode==null ? new List<T>()
				: ((jsonNode as JsonArray)??throw ApiRowValues.MakeInvalidAnswer(_operationId,"a list")).Select(x => ReadRow<T>(x)??throw ApiRowValues.MakeInvalidAnswer(_operationId,"a row")).ToList();
		}

		private void FillFamily(FamilyModule familyModule,JsonObject jsonObject) {
			List<DbPatient> listPatients=ReadMembers(jsonObject["Family"]?["Members"],familyModule.MemberFacts,_operationId);
			LoadData.ListAges=familyModule.MemberFacts.Select(x => new FamilyModules.MemberAge { PatNum=x.PatNum,Years=x.AgeYears??-1,Months=x.AgeMonths??0 }).ToList();
			LoadData.Fam=new DbFamily(listPatients);
			LoadData.Pat=LoadData.Fam.GetPatient(Question.PatNum)??throw ApiRowValues.MakeInvalidAnswer(_operationId,"the patient");
			LoadData.ListPatientsOther=familyModule.OtherPatients.Select(x => new DbPatient { PatNum=x.PatNum,LName=x.LName,FName=x.FName,MiddleI=x.MiddleI,Preferred=x.Preferred }).ToList();
			LoadData.ListMergeLinks=familyModule.MemberFacts.Where(x => x.IsMerged).Select(x => MakeMergeLink(x.PatNum)).ToList();
			LoadData.ResponsibleParty=LoadData.GetPatientNamed(LoadData.Pat.ResponsParty);
		}

		///<summary>The family's rows as a module's answer has them, each with what the answer says of the person besides. Throws ApiException.</summary>
		internal static List<DbPatient> ReadMembers(JsonNode? jsonNodeMembers,IReadOnlyList<PatientMemberFacts> listFacts,string operationId) {
			List<DbPatient> listPatients=((jsonNodeMembers as JsonArray)??throw ApiRowValues.MakeInvalidAnswer(operationId,"Family"))
				.Select(x => (DbPatient)ApiRowValues.FromRead(ApiRowTables.Get<DbPatient>(),(x as JsonObject)??throw ApiRowValues.MakeInvalidAnswer(operationId,"a row"),operationId)).ToList();
			Dictionary<long,PatientMemberFacts> dictFacts=listFacts.ToDictionary(x => x.PatNum);
			foreach(DbPatient patient in listPatients) {
				if(!dictFacts.TryGetValue(patient.PatNum,out PatientMemberFacts? patientMemberFacts)) {
					throw ApiRowValues.MakeInvalidAnswer(operationId,nameof(FamilyModule.MemberFacts));
				}
				if(patient.Birthdate.Year<1880) {//left out for a user who may not see it; the age is told all the same
					patient.AgeTold=patientMemberFacts.AgeYears;
				}
				patient.Specialty=patientMemberFacts.Specialty==null ? "" : Defs.GetName(DefCat.ClinicSpecialty,patientMemberFacts.Specialty.Value);
			}
			return listPatients;
		}

		///<summary>That somebody was merged and nobody into them since is all that the module asks of the links.</summary>
		private static PatientLink MakeMergeLink(long patNum) {
			return new PatientLink { PatNumFrom=patNum,LinkType=PatientLinkType.Merge };
		}

		private void FillInsurance(FamilyModule familyModule,JsonObject jsonObject) {
			LoadData.ListPatPlans=new List<PatPlan>();
			LoadData.ListInsSubs=new List<InsSub>();
			LoadData.ListInsPlans=new List<InsPlan>();
			LoadData.ListCarriers=new List<DbCarrier>();
			LoadData.ListEmployers=new List<DbEmployer>();
			JsonArray? jsonArrayItems=(jsonObject["Insurance"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(x => (long?)x["PatNum"]==Question.PatNum)?["Items"] as JsonArray;
			foreach(JsonNode? item in jsonArrayItems??new JsonArray()) {
				LoadData.ListPatPlans.Add(ReadRow<PatPlan>(item?["PatPlan"])??throw ApiRowValues.MakeInvalidAnswer(_operationId,"PatPlan"));
				LoadData.ListInsSubs.Add(ReadRow<InsSub>(item?["InsSub"])??throw ApiRowValues.MakeInvalidAnswer(_operationId,"InsSub"));
				LoadData.ListInsPlans.Add(ReadRow<InsPlan>(item?["InsPlan"])??throw ApiRowValues.MakeInvalidAnswer(_operationId,"InsPlan"));
				if(ReadRow<DbCarrier>(item?["Carrier"]) is DbCarrier carrier) {
					LoadData.ListCarriers.Add(carrier);
				}
				if(ReadRow<DbEmployer>(item?["Employer"]) is DbEmployer employer) {
					LoadData.ListEmployers.Add(employer);
				}
			}
			LoadData.ListInsSubs=LoadData.ListInsSubs.GroupBy(x => x.InsSubNum).Select(x => x.First()).ToList();
			LoadData.ListInsPlans=LoadData.ListInsPlans.GroupBy(x => x.PlanNum).Select(x => x.First()).ToList();
			LoadData.ListBenefits=ReadRows<Benefit>(jsonObject["Benefits"]);
			LoadData.ListBenefits.Sort();//the program's own order, which the API does not know
			LoadData.ListInsPendings=ReadRows<InsPending>(jsonObject["InsPendings"]);
			LoadData.ListInsHistDates=(familyModule.InsHistory??new List<FamilyModuleInsHistoryItem>()).Select(x => new FamilyModules.InsHistDatesRow {
				PatPlanNum=x.PatPlanNum,Key=new InsHistCategory { CodeGroupNum=x.CodeGroupNum,Quadrant=x.Quadrant }.Key,ListDates=x.Dates.Select(y => y.ToDateTime(TimeOnly.MinValue)).ToList() }).ToList();
			LoadData.DiscountPlanSub=ReadRow<DiscountPlanSub>(jsonObject["DiscountPlanSub"]);
			LoadData.DiscountPlan=ReadRow<DiscountPlan>(jsonObject["DiscountPlan"]);
		}

		private void FillSuperFamily(FamilyModule familyModule) {
			LoadData.SuperFamilyMembers=new List<DbPatient>();
			LoadData.ListPatFieldsSuperFam=new List<PatField>();
			foreach(FamilyModuleSuperFamilyMembersItem member in familyModule.SuperFamilyMembers??new List<FamilyModuleSuperFamilyMembersItem>()) {
				LoadData.SuperFamilyMembers.Add(new DbPatient { PatNum=member.PatNum,Guarantor=member.Guarantor,SuperFamily=LoadData.Pat.SuperFamily,LName=member.LName,FName=member.FName,MiddleI=member.MiddleI,
					Preferred=member.Preferred,PatStatus=ToStatus(member.PatStatus),HasSuperBilling=member.HasSuperBilling });
				if(member.IsMerged && !LoadData.ListMergeLinks.Exists(x => x.PatNumFrom==member.PatNum)) {
					LoadData.ListMergeLinks.Add(MakeMergeLink(member.PatNum));
				}
				LoadData.ListPatFieldsSuperFam.AddRange((member.PatFields??new List<FamilyModuleSuperFamilyMembersItemPatFieldsItem>())
					.Select(x => new PatField { PatNum=member.PatNum,FieldName=x.FieldName,FieldValue=x.FieldValue }));
			}
			LoadData.SuperFamilyGuarantors=LoadData.SuperFamilyMembers.FindAll(x => x.PatNum==x.Guarantor);
		}

		private void FillClones(FamilyModule familyModule) {
			List<FamilyModuleClonesItem> listClones=familyModule.Clones??new List<FamilyModuleClonesItem>();
			LoadData.ListPatientsClones=listClones.Select(x => new DbPatient { PatNum=x.PatNum,LName=x.LName,FName=x.FName,MiddleI=x.MiddleI,Preferred=x.Preferred,
				PatStatus=ToStatus(x.PatStatus),ClinicNum=x.ClinicNum??0 }).ToList();
			LoadData.ListDefLinksSpecialty=listClones.Where(x => x.Specialty!=null).Select(x => new DefLink { FKey=x.PatNum,DefNum=x.Specialty!.Value,LinkType=DefLinkType.Patient }).ToList();
		}

		private static PatientStatus ToStatus(string patStatus) {
			return Enum.TryParse(patStatus,out PatientStatus patientStatus) ? patientStatus : throw ApiRowValues.MakeInvalidAnswer(_operationId,"PatStatus");
		}

		///<summary>What the small picture is made of.</summary>
		private static DbDocument? MakePicture(ApiDocument? apiDocument) {
			if(apiDocument==null) {
				return null;
			}
			return new DbDocument {
				DocNum=apiDocument.DocNum??0,PatNum=apiDocument.PatNum??0,DocCategory=apiDocument.DocCategory??0,Description=apiDocument.Description??"",FileName=apiDocument.FileName??"",
				DateCreated=apiDocument.DateCreated==null ? DateTime.MinValue : PracticeClock.FromApi(apiDocument.DateCreated.Value),
				DateTStamp=apiDocument.DateTStamp==null ? DateTime.MinValue : PracticeClock.FromApi(apiDocument.DateTStamp.Value),
				ImgType=Enum.TryParse(apiDocument.ImgType,out ImageType imageType) ? imageType : ImageType.Document,
				IsFlipped=apiDocument.IsFlipped??false,DegreesRotated=(float)(apiDocument.DegreesRotated??0),IsCropOld=apiDocument.IsCropOld??false,
				CropX=apiDocument.CropX??0,CropY=apiDocument.CropY??0,CropW=apiDocument.CropW??0,CropH=apiDocument.CropH??0,WindowingMin=apiDocument.WindowingMin??0,WindowingMax=apiDocument.WindowingMax??0,
				MountItemNum=apiDocument.MountItemNum??0,ToothNumbers=apiDocument.ToothNumbers??"",Note=apiDocument.Note??"",Signature="",Thumbnail="",
			};
		}
	}

	public static class FamilyModuleReads {
		///<summary>FamilyModules.GetLoadData, for a caller that waits for it. isOpening: the patient's record is opened, which the API writes down; else it is read once more. Throws ApiException.</summary>
		internal static FamilyModules.LoadData GetLoadData(long patNum,bool isOpening) {
			FamilyModuleQuestion familyModuleQuestion=new FamilyModuleQuestion(patNum,FamilyModuleQuestion.GetPartsShown());
			ApiCall apiCall=familyModuleQuestion.MakeCall();
			apiCall.IsBackground=!isOpening;
			return new FamilyModuleData(familyModuleQuestion,SetupLists.SetupListCalls.Send<JsonObject>(apiCall).Value!).LoadData;
		}
	}
}
