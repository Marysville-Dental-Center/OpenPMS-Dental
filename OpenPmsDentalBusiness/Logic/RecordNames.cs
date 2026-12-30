// NAMES (docs/specs/record-names.md): a record of the practice named the way staff know it (a claim by its patient, date of service, carrier
// and which insurance, amount and status), never by its internal number. The names are made here, for the screen; texts that are stored or
// logged keep the numbers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>NAMES: the kinds of record a text may name by number.</summary>
	public enum RecordKind {
		Claim,
		Patient,
		Procedure,
		Appointment,
		Task,
		TaskList,
		Delivery,
		Mailing,
		Era,
		Payment,
		InsPlan,
		Carrier,
		Provider,
		User,
		Clearinghouse,
		///<summary>A card transaction of the OpenPMS API (MA-ROUTE-LEDGER): only the API can name it.</summary>
		CardTransaction,
		///<summary>A supply (specification b1486fa), named by its description.</summary>
		Supply,
		//NAMES-2 (record-names-2.md, section 3): the program's own kinds, named in stored texts; not kinds of the OpenPMS API's RecordReference.
		///<summary>An image (document).</summary>
		Image,
		Mount,
		///<summary>A payment plan (payplan).</summary>
		PayPlan,
		///<summary>An insurance payment (claimpayment).</summary>
		InsPayment,
		Adjustment,
		Statement,
		Sheet,
		EForm,
		Clinic,
	}

	///<summary>NAMES: a record a text names: its kind and number, and the exact words in the text that name it ("claim 1234", "claims 1240, 1241"
	///is one reference per number, each with its own number's words). Text is "" for the record a text is about without naming it (an alert's
	///key).</summary>
	public sealed class RecordReference {
		public RecordKind Kind { get; }
		public long Num { get; }
		public string Text { get; }
		///<summary>NAMES-API (record-names.md, section 8): the record named by the OpenPMS API (RecordReference.Name, Problem.references[].name), shown
		///in place of Text without reading the practice database; null when the API sent none (an older API, a record the user may not see, a
		///reference of the program's own). Patient data: shown only, never logged or stored.</summary>
		public string? Name { get; }
		///<summary>NAMES-WITHHELD (record-names.md, section 8): the OpenPMS API left the name out on purpose (RecordReference.Withheld: a record the
		///user may not see by permission or clinic, a patient's token, a shared device); the record is shown by its kind alone and the program reads
		///no name of its own. Name is then null.</summary>
		public bool IsWithheld { get; }

		///<summary>READS-SIGNALS: beside Name, where the API says them: for a narrow place, without its leading words, its patient (0: none was said), and that it isn't there any more.</summary>
		public string? NameShort { get; }
		public string? Subject { get; }
		public long PatNum { get; }
		public bool IsGone { get; }

		public RecordReference(RecordKind recordKind,long num,string text="",string? name=null,bool isWithheld=false,string? nameShort=null,string? subject=null,long patNum=0,bool isGone=false) {
			Kind=recordKind;
			Num=num;
			Text=text??"";
			IsWithheld=isWithheld;
			Name=isWithheld || string.IsNullOrEmpty(name) ? null : name;
			if(Name==null) {
				return;
			}
			NameShort=string.IsNullOrEmpty(nameShort) ? null : nameShort;
			Subject=string.IsNullOrEmpty(subject) ? null : subject;
			PatNum=patNum;
			IsGone=isGone;
		}
	}

	///<summary>NAMES: a record's names: Short for a list's row ("Sampleton, Alex, 06/10/2026, Example Dental Benefits"), Full for the details and
	///messages. IsFound false: the record is gone and both say so by its kind.</summary>
	public sealed class RecordName {
		public RecordKind Kind { get; }
		public long Num { get; }
		public string Short { get; }
		public string Full { get; }
		public bool IsFound { get; }
		///<summary>The patient the record belongs to, 0 when none: a double-click on a claim or an appointment opens it with its patient.</summary>
		public long PatNum { get; }
		///<summary>For a list's row after its title ("An unpaid claim needs a follow-up: Sampleton, Alex, 06/10/2026, Example Dental Benefits"): the
		///short name without its leading words.</summary>
		public string Subject { get; }
		///<summary>NAMES-API: named by the OpenPMS API (RecordReference.Name), not read from the practice database; its PatNum is then 0 unless the answer says it.</summary>
		public bool IsNamedByApi { get; }
		///<summary>NAMES-WITHHELD: the clinic of the record the program read (a claim's, a patient's, a procedure's, an appointment's, a payment's; a
		///delivery's or a mailing's that of its claim), for the clinic rule (RecordNames.HideUnseen); null for a kind without one or a name the API
		///gave. 0 is everyone's.</summary>
		public long? ClinicNum { get; }
		///<summary>NAMES-2: the record is named by its kind alone because the user may not see it (GetKindOnly), not because it is gone; a stored
		///text keeps its words for it (StoredTextNames.Render).</summary>
		public bool IsHidden { get; }

		public RecordName(RecordKind recordKind,long num,string nameShort,string nameFull,bool isFound,long patNum=0,string? subject=null,
			bool isNamedByApi=false,long? clinicNum=null,bool isHidden=false)
		{
			Kind=recordKind;
			Num=num;
			Short=nameShort;
			Full=nameFull;
			IsFound=isFound;
			PatNum=patNum;
			Subject=subject??nameShort;
			IsNamedByApi=isNamedByApi;
			ClinicNum=clinicNum;
			IsHidden=isHidden;
		}

		///<summary>NAMES-WITHHELD: the same name with the clinic of the record it was read from.</summary>
		public RecordName WithClinic(long clinicNum) {
			return new RecordName(Kind,Num,Short,Full,IsFound,PatNum,Subject,IsNamedByApi,clinicNum,IsHidden);
		}
	}

	///<summary>NAMES: the names read for one screen, by kind and number.</summary>
	public sealed class RecordNameBook {
		private readonly Dictionary<(RecordKind,long),RecordName> _dictNames=new Dictionary<(RecordKind,long),RecordName>();

		public static readonly RecordNameBook Empty=new RecordNameBook();

		public void Add(RecordName recordName) {
			_dictNames[(recordName.Kind,recordName.Num)]=recordName;
		}

		///<summary>The record's names; null when they were not read (the text then keeps its number).</summary>
		public RecordName? Get(RecordKind recordKind,long num) {
			return _dictNames.TryGetValue((recordKind,num),out RecordName? recordName) ? recordName : null;
		}

		public int Count => _dictNames.Count;

		public IEnumerable<RecordName> GetAll() {
			return _dictNames.Values;
		}

		///<summary>A new book with both books' names (the second's win), for a list read in pages.</summary>
		public static RecordNameBook Merge(RecordNameBook recordNameBookFirst,RecordNameBook recordNameBookSecond) {
			RecordNameBook recordNameBook=new RecordNameBook();
			foreach(RecordName recordName in recordNameBookFirst._dictNames.Values.Concat(recordNameBookSecond._dictNames.Values)) {
				recordNameBook.Add(recordName);
			}
			return recordNameBook;
		}
	}

	///<summary>NAMES: what a claim is named from, read from the practice database (RecordNameReader) or given by a test.</summary>
	public sealed class ClaimNameFacts {
		public long ClaimNum { get; set; }
		public long PatNum { get; set; }
		public string PatientName { get; set; }="";
		public DateTime DateService { get; set; }
		///<summary>The claim's ClaimType: P, S, PreAuth, Other, Cap.</summary>
		public string ClaimType { get; set; }="";
		public string CarrierName { get; set; }="";
		public double ClaimFee { get; set; }
		///<summary>The claim's ClaimStatus letter: U, H, W, P, S, R, I.</summary>
		public string ClaimStatus { get; set; }="";
		public DateTime DateSent { get; set; }
		public DateTime DateReceived { get; set; }
	}

	public static class RecordNames {
		///<summary>The word a text uses for the kind, singular ("claim"); a gone record is named "a deleted claim".</summary>
		public static string GetKindWord(RecordKind recordKind) {
			switch(recordKind) {
				case RecordKind.TaskList: return "task list";
				case RecordKind.Era: return "ERA";
				case RecordKind.InsPlan: return "insurance plan";
				case RecordKind.PayPlan: return "payment plan";
				case RecordKind.InsPayment: return "insurance payment";
				case RecordKind.CardTransaction: return "card transaction";
				case RecordKind.EForm: return "eForm";
				default: return recordKind.ToString().ToLowerInvariant();
			}
		}

		///<summary>The name of a record that is gone: "a deleted claim".</summary>
		public static RecordName GetGone(RecordKind recordKind,long num) {
			string name=Lans.g("RecordNames","a deleted")+" "+Lans.g("RecordNames",GetKindWord(recordKind));
			return new RecordName(recordKind,num,name,name,isFound:false);
		}

		///<summary>NAMES-API (record-names.md, section 8): the name the OpenPMS API gave a reference, as the program's own would be: the same words
		///in the list and the details, the subject without its leading words ("the claim of"), a record the API names gone ("a deleted claim") not
		///opened. NAMES-WITHHELD: a name the API withheld (RecordReference.IsWithheld), the record by its kind alone ("the claim"), not opened, as
		///the API's own: the program reads no name for it. Null when the reference has no name and none was withheld.</summary>
		public static RecordName? GetFromApi(RecordReference recordReference) {
			if(recordReference.IsWithheld) {
				return GetKindOnly(recordReference.Kind,recordReference.Num,isNamedByApi:true);
			}
			string? name=recordReference.Name;
			if(string.IsNullOrEmpty(name)) {
				return null;
			}
			bool isFound=!recordReference.IsGone && !name.StartsWith("a deleted ",StringComparison.OrdinalIgnoreCase);
			string nameShort=recordReference.NameShort??name;
			return new RecordName(recordReference.Kind,recordReference.Num,nameShort,name,isFound,isFound ? recordReference.PatNum : 0,recordReference.Subject??GetApiSubject(nameShort),isNamedByApi:true);
		}

		///<summary>The word of the OpenPMS API's RecordKind: the program's own, but for an image, which is a document there.</summary>
		public static string GetApiKind(RecordKind recordKind) => recordKind==RecordKind.Image ? "Document" : recordKind.ToString();

		///<summary>False for a kind that the program does not know, whose words stay as they are.</summary>
		public static bool TryGetKindOfApi(string? kind,out RecordKind recordKind) {
			recordKind=RecordKind.Image;
			return kind=="Document" || (!string.IsNullOrEmpty(kind) && kind!.All(x => char.IsAsciiLetter(x)) && Enum.TryParse(kind,ignoreCase:false,out recordKind) && Enum.IsDefined(typeof(RecordKind),recordKind));
		}

		///<summary>An API name without its leading words, for a list's row after its title, as the program's own names have it: "the claim of
		///Sampleton, Alex, ..." is "Sampleton, Alex, ..."; a delivery's or a mailing's that of its claim; a preauthorization keeps the word.</summary>
		private static string GetApiSubject(string name) {
			string subject=name;
			foreach(string prefix in new[] { "the delivery of ","the mailing of " }) {
				if(subject.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)) {
					subject=subject.Substring(prefix.Length);
					break;
				}
			}
			foreach(string prefix in new[] { "the claim of ","the appointment of ","the payment of ","the statement of " }) {
				if(subject.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) && subject.Length>prefix.Length) {
					return subject.Substring(prefix.Length);
				}
			}
			const string preauth="the preauthorization of ";
			if(subject.StartsWith(preauth,StringComparison.OrdinalIgnoreCase) && subject.Length>preauth.Length) {
				return "preauthorization "+subject.Substring(preauth.Length);
			}
			return subject;
		}

		///<summary>NAMES-API: a record the user may not see, by its kind alone ("the claim"): not opened, its number kept for the Numbers line.
		///isNamedByApi: the OpenPMS API withheld its name (NAMES-WITHHELD).</summary>
		public static RecordName GetKindOnly(RecordKind recordKind,long num,bool isNamedByApi=false) {
			string name=Lans.g("RecordNames","the")+" "+Lans.g("RecordNames",GetKindWord(recordKind));
			return new RecordName(recordKind,num,name,name,isFound:false,isNamedByApi:isNamedByApi,isHidden:true);
		}

		///<summary>NAMES-API (record-names.md, sections 4 and 8): the permissions, any one of which lets the user see the record by its name, the same
		///as the OpenPMS API's (its record_names, API-Service e7af1a5): a claim or an ERA, ClaimView; a patient or a payment, the Account module; a
		///procedure, the Chart, Treatment Plan or Account module; an appointment, the Appointments module; a delivery, ClaimSend or ClaimView; a
		///mailing, ClaimSend; an insurance plan, the Family module, ClaimView or the Treatment Plan module; a carrier, the Family module or
		///ClaimView. Empty for a kind any user may see by its name (a task, a task list, a provider, a user, a clearinghouse, a supply).</summary>
		public static EnumPermType[] GetPermissionsToSee(RecordKind recordKind) {
			switch(recordKind) {
				case RecordKind.Claim:
				case RecordKind.Era:
					return new[] { EnumPermType.ClaimView };
				case RecordKind.Patient:
				case RecordKind.Payment:
				case RecordKind.CardTransaction:
					return new[] { EnumPermType.AccountModule };
				case RecordKind.Procedure:
					return new[] { EnumPermType.ChartModule,EnumPermType.TPModule,EnumPermType.AccountModule };
				case RecordKind.Appointment:
					return new[] { EnumPermType.AppointmentsModule };
				case RecordKind.Delivery:
					return new[] { EnumPermType.ClaimSend,EnumPermType.ClaimView };
				case RecordKind.Mailing:
					return new[] { EnumPermType.ClaimSend };
				case RecordKind.InsPlan:
					return new[] { EnumPermType.FamilyModule,EnumPermType.ClaimView,EnumPermType.TPModule };
				case RecordKind.Carrier:
					return new[] { EnumPermType.FamilyModule,EnumPermType.ClaimView };
				//NAMES-2 (record-names-2.md, section 3): the program's own kinds.
				case RecordKind.Image:
				case RecordKind.Mount:
					return new[] { EnumPermType.ImagingModule };
				case RecordKind.PayPlan:
				case RecordKind.Adjustment:
				case RecordKind.Statement:
					return new[] { EnumPermType.AccountModule };
				case RecordKind.InsPayment:
					return new[] { EnumPermType.ClaimView,EnumPermType.InsPayEdit };
				case RecordKind.Sheet:
				case RecordKind.EForm:
					return new[] { EnumPermType.FamilyModule };
				default:
					return new EnumPermType[0];
			}
		}

		///<summary>NAMES-API: the names the program read, with each record the user may not see (GetPermissionsToSee, any one asked through funcIsAuthorized)
		///named by its kind alone. NAMES-WITHHELD: also each record of a clinic the user is restricted from (its ClinicNum not 0 and not in
		///enumerableClinicNumsSeen; null, no clinic restriction: GetClinicNumsSeen), as the OpenPMS API withholds it. A name the OpenPMS API gave
		///is kept: the API has applied its own rule.</summary>
		public static RecordNameBook HideUnseen(RecordNameBook recordNameBook,Func<EnumPermType,bool> funcIsAuthorized,
			IEnumerable<long>? enumerableClinicNumsSeen=null)
		{
			RecordNameBook recordNameBookSeen=new RecordNameBook();
			Dictionary<EnumPermType,bool> dictAuthorized=new Dictionary<EnumPermType,bool>();
			HashSet<long>? hashSetClinicNumsSeen=enumerableClinicNumsSeen==null ? null : new HashSet<long>(enumerableClinicNumsSeen);
			foreach(RecordName recordName in recordNameBook.GetAll()) {
				if(recordName.IsNamedByApi) {
					recordNameBookSeen.Add(recordName);
					continue;
				}
				EnumPermType[] arrayPermTypes=GetPermissionsToSee(recordName.Kind);
				bool isSeen=arrayPermTypes.Length==0 || arrayPermTypes.Any(x => {//any one of them is enough, as the API's rule
					if(!dictAuthorized.TryGetValue(x,out bool isAuthorized)) {
						isAuthorized=funcIsAuthorized(x);
						dictAuthorized[x]=isAuthorized;
					}
					return isAuthorized;
				});
				if(isSeen && hashSetClinicNumsSeen!=null && recordName.ClinicNum!=null && recordName.ClinicNum.Value!=0
					&& !hashSetClinicNumsSeen.Contains(recordName.ClinicNum.Value))
				{
					isSeen=false;
				}
				recordNameBookSeen.Add(isSeen ? recordName : GetKindOnly(recordName.Kind,recordName.Num));
			}
			return recordNameBookSeen;
		}

		///<summary>NAMES-WITHHELD (record-names.md, section 8): the clinics whose records a user sees by name, as Clinics.GetAllForUserod restricts them:
		///null (no restriction) when clinics are off (PrefC.HasClinicsEnabled false, EasyNoClinics) or the user is not restricted
		///(ClinicIsRestricted false); else the clinics chosen for the user (userclinic), hidden ones too, and nothing else: a default clinic
		///that is not among them does not count, as for the OpenPMS API. Clinic 0 is everyone's (HideUnseen). Pure: the caller reads the user
		///and the preference.</summary>
		public static List<long>? GetClinicNumsSeen(bool hasClinicsEnabled,bool isClinicRestricted,IEnumerable<long> enumerableClinicNumsUser) {
			if(!hasClinicsEnabled || !isClinicRestricted) {
				return null;
			}
			return enumerableClinicNumsUser.Where(x => x!=0).Distinct().ToList();
		}

		///<summary>A claim: "the claim of Sampleton, Alex, 06/10/2026, Example Dental Benefits (primary), $412.00, Sent 06/12/2026"; a
		///preauthorization "the preauthorization of ..." and no date of service when it has none. Short, for a list: the patient, the date of service
		///and the carrier.</summary>
		public static RecordName GetClaimName(ClaimNameFacts claimNameFacts) {
			bool isPreAuth=claimNameFacts.ClaimType=="PreAuth";
			List<string> listShort=new List<string>();
			if(claimNameFacts.PatientName!="") {
				listShort.Add(claimNameFacts.PatientName);
			}
			if(claimNameFacts.DateService.Year>1880) {
				listShort.Add(claimNameFacts.DateService.ToShortDateString());
			}
			string which=GetWhichInsurance(claimNameFacts.ClaimType);
			string carrier=claimNameFacts.CarrierName.Trim();
			if(carrier!="") {
				listShort.Add(carrier);
			}
			List<string> listFull=new List<string>(listShort);
			if(carrier!="" && which!="") {
				listFull[listFull.Count-1]=carrier+" ("+which+")";
			}
			else if(which!="") {
				listFull.Add(which);
			}
			listFull.Add(claimNameFacts.ClaimFee.ToStringNetFx("c",CultureInfo.CurrentCulture));
			string status=GetClaimStatusText(claimNameFacts);
			if(status!="") {
				listFull.Add(status);
			}
			string kind=Lans.g("RecordNames",isPreAuth ? "the preauthorization of" : "the claim of");
			return new RecordName(RecordKind.Claim,claimNameFacts.ClaimNum,kind+" "+string.Join(", ",listShort),kind+" "+string.Join(", ",listFull),
				isFound:true,claimNameFacts.PatNum,(isPreAuth ? Lans.g("RecordNames","preauthorization")+" " : "")+string.Join(", ",listShort));
		}

		///<summary>Which insurance a claim is to, as the Account module names it: primary, secondary, preauthorization's own, other, capitation.</summary>
		public static string GetWhichInsurance(string claimType) {
			switch(claimType) {
				case "P": return Lans.g("RecordNames","primary");
				case "S": return Lans.g("RecordNames","secondary");
				case "Other": return Lans.g("RecordNames","other");
				case "Cap": return Lans.g("RecordNames","capitation");
				default: return "";
			}
		}

		///<summary>A claim's status as the Account module shows it, with its date where it has one: "Sent 06/12/2026", "Received 07/01/2026",
		///"Unsent", "Waiting to Send", "Hold Until Prior Received", "Hold for In Process", "Probably Sent".</summary>
		public static string GetClaimStatusText(ClaimNameFacts claimNameFacts) {
			switch(claimNameFacts.ClaimStatus) {
				case "U": return Lans.g("RecordNames","Unsent");
				case "W": return Lans.g("RecordNames","Waiting to Send");
				case "H": return Lans.g("RecordNames",ClaimReceiveRelated.HOLD_UNTIL_PRIOR_RECEIVED);
				case "I": return Lans.g("RecordNames","Hold for In Process");
				case "P": return Lans.g("RecordNames","Probably Sent");
				case "S":
					return Lans.g("RecordNames","Sent")+(claimNameFacts.DateSent.Year>1880 ? " "+claimNameFacts.DateSent.ToShortDateString() : "");
				case "R":
					return Lans.g("RecordNames","Received")+(claimNameFacts.DateReceived.Year>1880 ? " "+claimNameFacts.DateReceived.ToShortDateString() : "");
				default: return "";
			}
		}

		///<summary>A procedure: "D2391 #30 O, 06/30/2026, Sampleton, Alex" (the tooth and surfaces when it has them; the date when it is set).</summary>
		public static RecordName GetProcedureName(long procNum,string procCode,string tooth,string surfaces,DateTime dateProc,string patientName,long patNum) {
			List<string> listParts=new List<string> { GetProcedureWhat(procCode,tooth,surfaces,dateProc) };
			if(patientName!="") {
				listParts.Add(patientName);
			}
			string name=Lans.g("RecordNames","the procedure")+" "+string.Join(", ",listParts.Where(x => x!=""));
			return new RecordName(RecordKind.Procedure,procNum,name,name,isFound:true,patNum);
		}

		///<summary>NAMES-2: a procedure by what it is and its date, without its patient ("D2391 #30 O, 06/30/2026"), for a window that shows one
		///patient's procedures (an ERA's claim).</summary>
		public static string GetProcedureWhat(string procCode,string tooth,string surfaces,DateTime dateProc) {
			string what=procCode.Trim();
			if(tooth.Trim()!="") {
				what+=" #"+tooth.Trim();
			}
			if(surfaces.Trim()!="") {
				what+=" "+surfaces.Trim();
			}
			List<string> listParts=new List<string> { what };
			if(dateProc.Year>1880) {
				listParts.Add(dateProc.ToShortDateString());
			}
			return string.Join(", ",listParts.Where(x => x!=""));
		}

		///<summary>An appointment: "the appointment of Sampleton, Alex, 12/21/2026 10:00 AM" (an unscheduled one without its time).</summary>
		public static RecordName GetAppointmentName(long aptNum,string patientName,DateTime dateTimeApt,long patNum) {
			List<string> listParts=new List<string>();
			if(patientName!="") {
				listParts.Add(patientName);
			}
			if(dateTimeApt.Year>1880) {
				listParts.Add(dateTimeApt.ToShortDateString()+" "+dateTimeApt.ToShortTimeString());
			}
			string name=Lans.g("RecordNames","the appointment of")+" "+string.Join(", ",listParts);
			return new RecordName(RecordKind.Appointment,aptNum,name,name,isFound:true,patNum,string.Join(", ",listParts));
		}

		///<summary>A task: its text's first line, up to 60 characters, in quotes: the task "Call the payer about the crown".</summary>
		public static RecordName GetTaskName(long taskNum,string description,long patNum) {
			string line=GetFirstLine(description,60);
			string name=line=="" ? Lans.g("RecordNames","a task with no text") : Lans.g("RecordNames","the task")+" \""+line+"\"";
			return new RecordName(RecordKind.Task,taskNum,name,name,isFound:true,patNum);
		}

		///<summary>An ERA: "the ERA from Example Dental Plan of 12/18/2026" (the payer as the ERA names it).</summary>
		public static RecordName GetEraName(long etransNum,string payerName,DateTime dateTimeTrans) {
			List<string> listParts=new List<string> { Lans.g("RecordNames","the ERA") };
			if(payerName.Trim()!="") {
				listParts.Add(Lans.g("RecordNames","from")+" "+payerName.Trim());
			}
			if(dateTimeTrans.Year>1880) {
				listParts.Add(Lans.g("RecordNames","of")+" "+dateTimeTrans.ToShortDateString());
			}
			string name=string.Join(" ",listParts);
			return new RecordName(RecordKind.Era,etransNum,name,name,isFound:true);
		}

		///<summary>A patient's payment: "the payment of Sampleton, Alex, $120.00, 12/01/2026".</summary>
		public static RecordName GetPaymentName(long payNum,string patientName,double amount,DateTime datePay,long patNum) {
			List<string> listParts=new List<string>();
			if(patientName!="") {
				listParts.Add(patientName);
			}
			listParts.Add(amount.ToStringNetFx("c",CultureInfo.CurrentCulture));
			if(datePay.Year>1880) {
				listParts.Add(datePay.ToShortDateString());
			}
			string name=Lans.g("RecordNames","the payment of")+" "+string.Join(", ",listParts);
			return new RecordName(RecordKind.Payment,payNum,name,name,isFound:true,patNum);
		}

		///<summary>A record named by its own name (a patient, a carrier, a provider, a user, a clearinghouse, a task list, an insurance plan).</summary>
		public static RecordName GetPlainName(RecordKind recordKind,long num,string name,long patNum=0) {
			string nameClean=name.Trim();
			if(nameClean=="") {
				nameClean=Lans.g("RecordNames","a")+" "+Lans.g("RecordNames",GetKindWord(recordKind))+" "+Lans.g("RecordNames","with no name");
			}
			return new RecordName(recordKind,num,nameClean,nameClean,isFound:true,patNum);
		}

		///<summary>NAMES-2: a record named by its description and date: an image "the image Bitewing, 12/01/2026", a mount, a sheet, an eForm ("the
		///image" alone when it has neither).</summary>
		public static RecordName GetDescribedName(RecordKind recordKind,long num,string description,DateTime date,long patNum) {
			List<string> listParts=new List<string>();
			if(description.Trim()!="") {
				listParts.Add(description.Trim());
			}
			if(date.Year>1880) {
				listParts.Add(date.ToShortDateString());
			}
			string kind=Lans.g("RecordNames","the")+" "+Lans.g("RecordNames",GetKindWord(recordKind));
			string name=listParts.Count==0 ? kind : kind+" "+string.Join(", ",listParts);
			return new RecordName(recordKind,num,name,name,isFound:true,patNum,listParts.Count==0 ? kind : string.Join(", ",listParts));
		}

		///<summary>NAMES-2: a payment plan "the payment plan of Sampleton, Alex, 12/01/2026", an adjustment "the adjustment Courtesy, -$20.00,
		///12/01/2026, Sampleton, Alex", a statement "the statement of Sampleton, Alex, 12/01/2026".</summary>
		public static RecordName GetAccountName(RecordKind recordKind,long num,string what,double? amount,DateTime date,string patientName,long patNum) {
			List<string> listParts=new List<string>();
			if(what.Trim()!="") {
				listParts.Add(what.Trim());
			}
			if(amount!=null) {
				listParts.Add(amount.Value.ToStringNetFx("c",CultureInfo.CurrentCulture));
			}
			if(date.Year>1880) {
				listParts.Add(date.ToShortDateString());
			}
			if(patientName!="") {
				listParts.Add(patientName);
			}
			string kind;
			switch(recordKind) {
				case RecordKind.Adjustment:
					kind=Lans.g("RecordNames","the adjustment");
					break;
				case RecordKind.Statement:
					kind=Lans.g("RecordNames","the statement of");
					//the patient first: "the statement of Sampleton, Alex, 12/01/2026"
					if(patientName!="") {
						listParts.Remove(patientName);
						listParts.Insert(0,patientName);
					}
					break;
				default:
					kind=Lans.g("RecordNames","the payment plan of");
					if(patientName!="") {
						listParts.Remove(patientName);
						listParts.Insert(0,patientName);
					}
					if(amount!=null) {//behind the date: "the payment plan of Sampleton, Alex, 12/01/2026, $1,200.00"
						string textAmount=amount.Value.ToStringNetFx("c",CultureInfo.CurrentCulture);
						listParts.Remove(textAmount);
						listParts.Add(textAmount);
					}
					break;
			}
			string name=kind+" "+string.Join(", ",listParts);
			return new RecordName(recordKind,num,name,name,isFound:true,patNum,string.Join(", ",listParts));
		}

		///<summary>NAMES-2: an insurance payment "the insurance payment from Example Dental Benefits, check 10442, $412.00, 12/18/2026".</summary>
		public static RecordName GetInsPaymentName(long claimPaymentNum,string carrierName,string checkNum,double checkAmt,DateTime checkDate) {
			List<string> listParts=new List<string>();
			if(carrierName.Trim()!="") {
				listParts.Add(Lans.g("RecordNames","from")+" "+carrierName.Trim());
			}
			if(checkNum.Trim()!="") {
				listParts.Add(Lans.g("RecordNames","check")+" "+checkNum.Trim());
			}
			listParts.Add(checkAmt.ToStringNetFx("c",CultureInfo.CurrentCulture));
			if(checkDate.Year>1880) {
				listParts.Add(checkDate.ToShortDateString());
			}
			string name=Lans.g("RecordNames","the insurance payment")+" "+string.Join(", ",listParts);
			return new RecordName(RecordKind.InsPayment,claimPaymentNum,name,name,isFound:true);
		}

		///<summary>A delivery or a mailing, named by the claim it sends when that is known ("the delivery of the claim of ..."), else by its kind; by
		///its claim's clinic (NAMES-WITHHELD).</summary>
		public static RecordName GetSendingName(RecordKind recordKind,long num,RecordName? recordNameClaim) {
			string kind=Lans.g("RecordNames",recordKind==RecordKind.Mailing ? "the mailing" : "the delivery");
			if(recordNameClaim==null || !recordNameClaim.IsFound) {
				return new RecordName(recordKind,num,kind,kind,isFound:true);
			}
			return new RecordName(recordKind,num,kind+" "+Lans.g("RecordNames","of")+" "+recordNameClaim.Short,
				kind+" "+Lans.g("RecordNames","of")+" "+recordNameClaim.Full,isFound:true,recordNameClaim.PatNum,recordNameClaim.Subject,
				clinicNum:recordNameClaim.ClinicNum);
		}

		///<summary>The first line of a text, cleaned of control characters, at most maxLength characters (an ellipsis when cut).</summary>
		public static string GetFirstLine(string? text,int maxLength) {
			if(string.IsNullOrEmpty(text)) {
				return "";
			}
			string line=text!.Replace("\r\n","\n").Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x!="")??"";
			line=new string(line.Where(x => !char.IsControl(x)).ToArray());
			if(line.Length>maxLength) {
				line=line.Substring(0,maxLength-1).TrimEnd()+"…";
			}
			return line;
		}
	}
}
