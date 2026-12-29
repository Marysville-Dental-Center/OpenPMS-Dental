// API-READS, RD-2 (docs/port-notes/READS-RECALLS.md, sections 1 to 3): the three tabs of the Recall List through the OpenPMS API: what each asks (listRecallList, listRecallReminders,
// listReactivationList), and the answers for the tabs Reminders and Reactivations made into what the window draws from the database today. Facts come from the API; the words are made here.
// Off in this build (ApiRouting.AreasReadInThisBuild).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.RecallsArea {
	///<summary>The filters of the tab Recalls. Keys: 0 for all.</summary>
	public sealed class RecallListFilter {
		///<summary>MinValue: from the beginning, with the recalls that have no due date.</summary>
		public DateTime DateFrom { get; set; }
		///<summary>Included. MaxValue: without an end.</summary>
		public DateTime DateTo { get; set; }=DateTime.MaxValue;
		public bool DoGroupFamilies { get; set; }
		public long ProvNum { get; set; }
		///<summary>Null: all clinics that the user may use, and patients without one. 0: patients without a clinic.</summary>
		public long? ClinicNum { get; set; }
		public long SiteNum { get; set; }
		public RecallListSort Sort { get; set; }
		public RecallListShowNumberReminders ShowReminders { get; set; }
		public bool DoShowReminded { get; set; }
		public bool IsConflictingTypesOnly { get; set; }
		///<summary>Empty: all that the practice shows in the list.</summary>
		public IReadOnlyList<long> RecallTypeNums { get; set; }=Array.Empty<long>();
	}

	///<summary>The filters of the tab Reactivations. Keys: 0 for all.</summary>
	public sealed class ReactivationListFilter {
		///<summary>Last seen before this day, which is not included. MaxValue: without an end.</summary>
		public DateTime DateSince { get; set; }=DateTime.MaxValue;
		///<summary>Last seen on or after this day. MinValue: from the beginning.</summary>
		public DateTime DateStop { get; set; }
		public bool DoGroupFamilies { get; set; }
		public bool DoShowDoNotContact { get; set; }
		public bool IsInactiveIncluded { get; set; }
		public long ProvNum { get; set; }
		///<summary>As in RecallListFilter.</summary>
		public long? ClinicNum { get; set; }
		public long SiteNum { get; set; }
		public long BillingType { get; set; }
		public ReactivationListSort Sort { get; set; }
		public RecallListShowNumberReminders ShowContacts { get; set; }
	}

	///<summary>What is asked, as the parameters of the call; one without a value is left out.</summary>
	public static class RecallListQuestions {
		public static List<(string name,string? value)> OfRecalls(RecallListFilter recallListFilter) {
			return Without(new (string name,string? value)[] {
				//Both always: left out, they would be the days of the practice's preferences.
				("DateStart",ToText(recallListFilter.DateFrom)),
				("DateEnd",ToText(recallListFilter.DateTo)),
				("ProvNum",ToKey(recallListFilter.ProvNum)),
				("ClinicNum",ToText(recallListFilter.ClinicNum)),
				("SiteNum",ToKey(recallListFilter.SiteNum)),
				("RecallTypeNums",ToText(recallListFilter.RecallTypeNums)),
				("NumReminders",ToCount(recallListFilter.ShowReminders)),
				("IncludeReminded",ToFlag(recallListFilter.DoShowReminded)),
				("ConflictingTypesOnly",ToFlag(recallListFilter.IsConflictingTypesOnly)),
				("GroupByFamily",ToFlag(recallListFilter.DoGroupFamilies)),
				("Order",ToOrder(recallListFilter.Sort)),
			});
		}

		///<summary>dateTo is included. listClinicNums as the window's box gives them: empty for all.</summary>
		public static List<(string name,string? value)> OfReminders(DateTime dateFrom,DateTime dateTo,IReadOnlyList<long> listClinicNums) {
			return Without(new (string name,string? value)[] {
				("DateFrom",dateFrom.Year<1880 ? null : ToText(dateFrom)),
				("DateTo",dateTo.Date==DateTime.MaxValue.Date ? null : ToText(dateTo)),
				("ClinicNums",ToText(listClinicNums)),
			});
		}

		///<summary>countContactMax: the preference ReactivationCountContactMax.</summary>
		public static List<(string name,string? value)> OfReactivations(ReactivationListFilter reactivationListFilter,int countContactMax) {
			string? count=ToCount(reactivationListFilter.ShowContacts);
			if(count!=null && countContactMax>0 && countContactMax<(int)reactivationListFilter.ShowContacts-1 && reactivationListFilter.ShowContacts!=RecallListShowNumberReminders.SixPlus) {
				count=ToText(countContactMax);//as Reactivations.GetReactivationList: nobody is contacted more often
			}
			return Without(new (string name,string? value)[] {
				("DateLastSeenFrom",reactivationListFilter.DateStop.Year<1880 ? null : ToText(reactivationListFilter.DateStop)),
				("DateLastSeenBefore",reactivationListFilter.DateSince.Date==DateTime.MaxValue.Date ? null : ToText(reactivationListFilter.DateSince)),
				("ProvNum",ToKey(reactivationListFilter.ProvNum)),
				("ClinicNum",ToText(reactivationListFilter.ClinicNum)),
				("SiteNum",ToKey(reactivationListFilter.SiteNum)),
				("BillingType",ToKey(reactivationListFilter.BillingType)),
				("NumContacts",count),
				("IncludeInactive",ToFlag(reactivationListFilter.IsInactiveIncluded)),
				("IncludeDoNotContact",ToFlag(reactivationListFilter.DoShowDoNotContact)),
				("GroupByFamily",ToFlag(reactivationListFilter.DoGroupFamilies)),
				("Order",ToOrder(reactivationListFilter.Sort)),
			});
		}

		public static ApiListQuestion AskRecalls(RecallListFilter recallListFilter) => new ApiListQuestion(ApiOperations.ListRecallList,OfRecalls(recallListFilter));

		public static ApiListQuestion AskReminders(DateTime dateFrom,DateTime dateTo,IReadOnlyList<long> listClinicNums) {
			return new ApiListQuestion(ApiOperations.ListRecallReminders,OfReminders(dateFrom,dateTo,listClinicNums));
		}

		public static ApiListQuestion AskReactivations(ReactivationListFilter reactivationListFilter,int countContactMax) {
			return new ApiListQuestion(ApiOperations.ListReactivationList,OfReactivations(reactivationListFilter,countContactMax));
		}

		private static string ToOrder(RecallListSort recallListSort) {
			switch(recallListSort) {
				case RecallListSort.DueDate:
					return "DueDate";
				case RecallListSort.Alphabetical:
					return "Name";
				case RecallListSort.BillingType:
					return "BillingType";
				default:
					throw new ArgumentOutOfRangeException(nameof(recallListSort));
			}
		}

		private static string ToOrder(ReactivationListSort reactivationListSort) {
			switch(reactivationListSort) {
				case ReactivationListSort.LastContacted:
					return "LastContact";
				case ReactivationListSort.BillingType:
					return "BillingType";
				case ReactivationListSort.Alphabetical:
					return "Name";
				case ReactivationListSort.LastSeen:
					return "LastSeen";
				default:
					throw new ArgumentOutOfRangeException(nameof(reactivationListSort));
			}
		}

		///<summary>All: null. 6 is six and more, for the API as for the program.</summary>
		private static string? ToCount(RecallListShowNumberReminders recallListShowNumberReminders) {
			return recallListShowNumberReminders==RecallListShowNumberReminders.All ? null : ToText((int)recallListShowNumberReminders-1);
		}

		private static List<(string name,string? value)> Without(IEnumerable<(string name,string? value)> parameters) => parameters.Where(x => !string.IsNullOrEmpty(x.value)).ToList();

		private static string? ToFlag(bool value) => value ? "true" : null;

		private static string? ToKey(long key) => key>0 ? ToText(key) : null;

		private static string? ToText(long? value) => value?.ToString(CultureInfo.InvariantCulture);

		private static string ToText(int value) => value.ToString(CultureInfo.InvariantCulture);

		private static string ToText(DateTime dateTime) => dateTime.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);

		private static string ToText(IReadOnlyList<long> listKeys) => string.Join(",",listKeys.Distinct().Select(x => x.ToString(CultureInfo.InvariantCulture)));
	}

	///<summary>The answers. Each throws ApiException (invalid_answer) for one that cannot be used.</summary>
	public static class RecallListReads {
		private const string LAN_THIS="FormRecallList";

		///<summary>The tab Reminders, as Recalls.GetRecentRecalls gives it, in the API's order.</summary>
		public static List<Recalls.RecallRecent> ReadReminders(JsonObject jsonObject) {
			return Read<RecallReminderList>(ApiOperations.ListRecallReminders,jsonObject).Items.Select(x => new Recalls.RecallRecent {
				PatNum=x.PatNum,RecallNum=x.RecallNum??0,DateSent=PracticeClock.FromApi(x.DateTimeSent),ReminderType=GetReminderType(x),DueDate=ToDate(x.DateDue),
				RecallType=RecallTypes.GetDescription(x.RecallTypeNum??0),RecallStatus=Defs.GetName(DefCat.RecallUnschedStatus,x.RecallStatus??0),
				PatientName=x.LName+", "+x.FName,Age=x.AgeYears??0,CommSource=ApiEmail.ParseEnum(x.CommSource,CommItemSource.User) }).ToList();
		}

		private static string GetReminderType(RecallReminder recallReminder) {
			switch(recallReminder.Way) {
				case "OnlineByItself":
					return Lans.g(LAN_THIS,"Automatic Web Sched Recall");
				case "OnlineByHand":
					return Lans.g(LAN_THIS,"Manual Web Sched Recall");
			}
			return Enum.TryParse(recallReminder.Mode,out CommItemMode commItemMode) && Enum.IsDefined(commItemMode) ? Lans.g(LAN_THIS,commItemMode.GetDescription()) : Lans.g(LAN_THIS,"UNKNOWN");
		}

		///<summary>The tab Reactivations, with the columns of Reactivations.GetReactivationList that are drawn or used, in the API's order.</summary>
		public static DataTable ReadReactivations(JsonObject jsonObject,bool doGroupFamilies) {
			DataTable table=new DataTable();
			foreach(string name in new[] { "PatNum","LName","FName","MiddleI","Preferred","Guarantor","PatStatus","Age","PriProv","BillingType","ClinicNum","SiteNum","PreferRecallMethod","ContactMethod",
				"HmPhone","WirelessPhone","WkPhone","Email","DateLastContacted","ContactedCount","ReactivationNum","ReactivationStatus","DoNotContact","ReactivationNote","GuarNum","GuarLName","GuarFName" })
			{
				table.Columns.Add(name);
			}
			table.Columns.Add("DateLastProc",typeof(DateTime));
			foreach(ReactivationListRow item in Read<ReactivationListRowList>(ApiOperations.ListReactivationList,jsonObject).Items) {
				ContactMethod contactMethod=ApiEmail.ParseEnum(item.PreferRecallMethod,ContactMethod.None);
				string email=(doGroupFamilies ? item.GuarantorEmail : item.Email)??"";
				DataRow row=table.NewRow();
				row["PatNum"]=ToText(item.PatNum);
				row["LName"]=item.LName;
				row["FName"]=item.FName;
				row["MiddleI"]=item.MiddleI;
				row["Preferred"]=item.Preferred;
				row["Guarantor"]=ToText(item.Guarantor);
				row["PatStatus"]=ToText((int)ApiEmail.ParseEnum(item.PatStatus,PatientStatus.Patient));
				row["Age"]=ToText(item.AgeYears??0);
				row["PriProv"]=ToText(item.PriProv??0);
				row["BillingType"]=Defs.GetName(DefCat.BillingTypes,item.BillingType??0);
				row["ClinicNum"]=ToText(item.ClinicNum??0);
				row["SiteNum"]=ToText(item.SiteNum??0);
				row["PreferRecallMethod"]=ToText((int)contactMethod);
				row["ContactMethod"]=Recalls.GetContactFromMethod(contactMethod,doGroupFamilies,item.HmPhone??"",item.WkPhone??"",item.WirelessPhone??"",email,email);
				row["HmPhone"]=item.HmPhone??"";
				row["WirelessPhone"]=item.WirelessPhone??"";
				row["WkPhone"]=item.WkPhone??"";
				row["Email"]=email;
				row["DateLastProc"]=ToDate(item.DateLastSeen);
				row["DateLastContacted"]=Reactivations.GetLastContactText(PracticeClock.FromApi(item.DateTimeLastContact));
				row["ContactedCount"]=ToText(item.NumContacts);
				row["ReactivationNum"]=ToText(item.ReactivationNum??0);
				row["ReactivationStatus"]=ToText(item.ReactivationStatus??0);
				row["DoNotContact"]=item.DoNotContact==true ? "1" : "0";
				row["ReactivationNote"]=item.ReactivationNote??"";
				row["GuarNum"]=ToText(item.Guarantor);
				row["GuarLName"]=item.GuarantorLName??"";
				row["GuarFName"]=item.GuarantorFName??"";
				table.Rows.Add(row);
			}
			return table;
		}

		#region What is asked when it is needed. Each waits for the answer and throws ApiException.
		///<summary>As Recalls.GetAddrTable: for the labels, postcards and e-mails of the recalls chosen, as they are now.</summary>
		public static DataTable GetRecallAddresses(List<long> listRecallNums,bool isGrouped) {
			DataTable tableRaw=new DataTable();
			foreach(string name in new[] { "RecallNum","PatNum","DateDue","numberOfReminders","LName","FName","MiddleI","Preferred","Email","Address","Address2","City","State","Zip","ClinicNum","Language","Guarantor",
				"guarLName","guarFName","guarEmail","guarAddress","guarAddress2","guarCity","guarState","guarZip","guarClinicNum","guarLanguage" })
			{
				tableRaw.Columns.Add(name);
			}
			foreach(long[] arrayRecallNums in listRecallNums.Distinct().Chunk(ApiTransport.ValuesPerCall)) {
				foreach(RecallListRow item in Read<RecallListRowList>(ApiOperations.ListRecallList,GetChosen(ApiOperations.ListRecallList,"RecallNums",arrayRecallNums)).Items) {
					RecallListRowPatientAddress? patientAddress=item.PatientAddress;
					RecallListRowGuarantorAddress? guarantorAddress=item.GuarantorAddress;
					if(patientAddress==null) {
						throw ApiRowValues.MakeInvalidAnswer(ApiOperations.ListRecallList.OperationId,nameof(item.PatientAddress));
					}
					tableRaw.Rows.Add(ToText(item.RecallNum),ToText(item.PatNum),ToDate(item.DateDue).ToShortDateString(),ToText(item.NumReminders??0),item.LName??"",item.FName??"",item.MiddleI??"",item.Preferred??"",
						item.Email??"",patientAddress.Address,patientAddress.Address2,patientAddress.City,patientAddress.State,patientAddress.Zip,ToText(patientAddress.ClinicNum??0),patientAddress.Language,
						ToText(item.Guarantor??0),item.GuarantorLName??"",item.GuarantorFName??"",item.GuarantorEmail??"",guarantorAddress?.Address??"",guarantorAddress?.Address2??"",guarantorAddress?.City??"",
						guarantorAddress?.State??"",guarantorAddress?.Zip??"",ToText(guarantorAddress?.ClinicNum??0),guarantorAddress?.Language??"");
				}
			}
			return Recalls.MakeAddrTable(tableRaw,listRecallNums,isGrouped);
		}

		///<summary>As Reactivations.GetAddrTable. Of a guarantor who is not chosen, the number of contacts, which chooses no letter here, is 0, and the preferred name is not known: a letter to the family begins
		///with the first name.</summary>
		public static DataTable GetReactivationAddresses(List<long> listPatNums,bool isGrouped) {
			Dictionary<long,Patient> dictPatients=new Dictionary<long,Patient>();
			Dictionary<long,Patient> dictGuarantors=new Dictionary<long,Patient>();
			Dictionary<long,int> dictNumContacts=new Dictionary<long,int>();
			foreach(long[] arrayPatNums in listPatNums.Distinct().Chunk(ApiTransport.ValuesPerCall)) {
				foreach(ReactivationListRow item in Read<ReactivationListRowList>(ApiOperations.ListReactivationList,GetChosen(ApiOperations.ListReactivationList,"PatNums",arrayPatNums)).Items) {
					ReactivationListRowPatientAddress? patientAddress=item.PatientAddress;
					ReactivationListRowGuarantorAddress? guarantorAddress=item.GuarantorAddress;
					if(patientAddress==null) {
						throw ApiRowValues.MakeInvalidAnswer(ApiOperations.ListReactivationList.OperationId,nameof(item.PatientAddress));
					}
					dictPatients[item.PatNum]=new Patient { PatNum=item.PatNum,LName=item.LName,FName=item.FName,MiddleI=item.MiddleI,Preferred=item.Preferred,Guarantor=item.Guarantor,Email=item.Email??"",
						Address=patientAddress.Address,Address2=patientAddress.Address2,City=patientAddress.City,State=patientAddress.State,Zip=patientAddress.Zip,ClinicNum=patientAddress.ClinicNum??0,
						Language=patientAddress.Language };
					dictNumContacts[item.PatNum]=item.NumContacts;
					if(guarantorAddress!=null) {//else their record is gone
						dictGuarantors[item.Guarantor]=new Patient { PatNum=item.Guarantor,LName=item.GuarantorLName??"",FName=item.GuarantorFName??"",MiddleI="",Preferred="",Guarantor=item.Guarantor,
							Email=item.GuarantorEmail??"",Address=guarantorAddress.Address,Address2=guarantorAddress.Address2,City=guarantorAddress.City,State=guarantorAddress.State,Zip=guarantorAddress.Zip,
							ClinicNum=guarantorAddress.ClinicNum??0,Language=guarantorAddress.Language };
					}
				}
			}
			foreach(Patient patientGuarantor in dictGuarantors.Values.Where(x => dictPatients.ContainsKey(x.PatNum))) {
				patientGuarantor.Preferred=dictPatients[patientGuarantor.PatNum].Preferred;
			}
			return Reactivations.MakeAddrTable(listPatNums,isGrouped,dictPatients,dictGuarantors,x => dictNumContacts.GetValueOrDefault(x));
		}

		private static JsonObject GetChosen(ApiOperation apiOperation,string name,long[] arrayKeys) {
			return ApiRecalls.SendRead<JsonObject>(new ApiCall(apiOperation) { Query=new[] { KeyValuePair.Create(name,string.Join(",",arrayKeys.Select(ToText))),KeyValuePair.Create("Parts","Addresses"),
				KeyValuePair.Create("Limit",ToText(arrayKeys.Length)) } }).Value!;
		}

		///<summary>As Commlogs.GetRecallUndoCount.</summary>
		public static int GetUndoCount(DateTime date) {
			return ApiRecalls.SendRead<CommlogUndoCount>(new ApiCall(ApiOperations.GetRecallUndoCount) { Query=new[] { KeyValuePair.Create("Date",date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)) } }).Value!.Count;
		}

		///<summary>Whether there is an entry of today about recalls in the patient's communication log.</summary>
		public static bool HasRecallCommlogToday(long patNum) {
			JsonObject jsonObject=ApiRecalls.SendRead<JsonObject>(new ApiCall(ApiOperations.ListCommlogs) { Query=new[] { KeyValuePair.Create("PatNum",ToText(patNum)),
				KeyValuePair.Create("CommType",ToText(Commlogs.GetTypeAuto(CommItemTypeAuto.RECALL))),KeyValuePair.Create("DateStart",DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)),
				KeyValuePair.Create("Limit","1") } }).Value!;
			return jsonObject["Items"] is JsonArray jsonArray ? jsonArray.Count>0 : throw ApiRowValues.MakeInvalidAnswer(ApiOperations.ListCommlogs.OperationId,"Items");
		}
		#endregion What is asked when it is needed

		private static T Read<T>(ApiOperation apiOperation,JsonObject jsonObject) where T:class {
			try {
				return jsonObject.Deserialize<T>(ApiJson.Options)??throw new JsonException();
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException || ex is FormatException) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Items");//the reason could quote a value
			}
		}

		private static DateTime ToDate(DateOnly? date) => date?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;

		private static string ToText(long value) => value.ToString(CultureInfo.InvariantCulture);
	}
}
