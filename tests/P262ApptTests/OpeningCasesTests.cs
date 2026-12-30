// The made-up cases of OpeningCases.json: which openings the search for an opening finds (ApptSearch), asked as its two windows ask: Advanced Appointment Search, and the search beside the schedule.
// Each case has its own rows on the scratch database. The OpenPMS API can run the same file. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using Crud=OpenPmsDentalBusiness.Crud;

namespace P262ApptTests {
	[TestClass]
	public class OpeningCasesTests {
		private static readonly string[] _arrayTables=new[] { "scheduleop.ScheduleOpNum","schedule.ScheduleNum","appointment.AptNum","apptviewitem.ApptViewItemNum","apptview.ApptViewNum",
			"providercliniclink.ProviderClinicLinkNum","operatory.OperatoryNum","provider.ProvNum","clinic.ClinicNum","definition.DefNum" };

		[TestInitialize]
		public void TestInitialize() {
			ApptDb.Begin();
		}

		[TestMethod]
		public void EveryCase_FindsTheOpeningsExpected_InTheirOrder() {
			using Stream stream=typeof(OpeningCasesTests).Assembly.GetManifestResourceStream("OpeningCases.json")!;
			using JsonDocument jsonDocument=JsonDocument.Parse(stream);
			List<long> listOpNumsHidden=Operatories.GetDeepCopy(true).Select(x => x.OperatoryNum).ToList();//those of the scratch database are nobody's in the cases
			List<string> listWrong=new List<string>();
			HashSet<string> hashSetNames=new HashSet<string>();
			try {
				if(listOpNumsHidden.Count>0) {
					DataCore.NonQ("UPDATE operatory SET IsHidden=1 WHERE OperatoryNum IN ("+string.Join(",",listOpNumsHidden)+")");
				}
				foreach(JsonElement jsonElement in jsonDocument.RootElement.GetProperty("Cases").EnumerateArray()) {
					string name=jsonElement.GetProperty("Name").GetString()!;
					Assert.IsTrue(hashSetNames.Add(name),"Two cases have one name: "+name);
					string expected=string.Join("; ",jsonElement.GetProperty("Expected").EnumerateArray().Select(x => GetText(x,"Start")+" "+GetText(x,"Operatory")+" "+GetText(x,"Provider")+" "+GetText(x,"BlockoutType")));
					string actual;
					try {
						actual=new OpeningCase(jsonElement).Run();
					}
					catch(Exception ex) when(!(ex is UnitTestAssertException)) {
						actual=ex.GetType().Name+" "+ex.StackTrace!.Split('\n').FirstOrDefault(x => x.Contains("OpenPmsDentalBusiness"))?.Trim();
					}
					if(actual!=expected) {
						listWrong.Add(name+"\r\n    expected "+expected+"\r\n    is       "+actual);
					}
				}
			}
			finally {
				if(listOpNumsHidden.Count>0) {
					DataCore.NonQ("UPDATE operatory SET IsHidden=0 WHERE OperatoryNum IN ("+string.Join(",",listOpNumsHidden)+")");
				}
				PrefT.UpdateBool(PrefName.EasyNoClinics,true);
				PrefT.UpdateInt(PrefName.AppointmentSearchBehavior,0);
				Cache.Refresh(InvalidType.AllLocal);
			}
			Assert.IsTrue(hashSetNames.Count>=40);
			Assert.AreEqual("",string.Join("\r\n",listWrong));
		}

		private static string GetText(JsonElement jsonElement,string name) {
			return jsonElement.TryGetProperty(name,out JsonElement jsonElementValue) && jsonElementValue.ValueKind!=JsonValueKind.Null ? jsonElementValue.GetString()! : "-";
		}

		private static IEnumerable<JsonElement> GetItems(JsonElement jsonElement,string name) {
			return jsonElement.TryGetProperty(name,out JsonElement jsonElementValue) ? jsonElementValue.EnumerateArray() : Enumerable.Empty<JsonElement>();
		}

		private static bool IsTrue(JsonElement jsonElement,string name) {
			return jsonElement.TryGetProperty(name,out JsonElement jsonElementValue) && jsonElementValue.GetBoolean();
		}

		///<summary>One case: its rows, the question, and the answer in words.</summary>
		private sealed class OpeningCase {
			private readonly JsonElement _jsonElement;
			private readonly Dictionary<string,long> _dictClinics=new Dictionary<string,long>();
			private readonly Dictionary<string,long> _dictProviders=new Dictionary<string,long>();
			private readonly Dictionary<string,long> _dictOperatories=new Dictionary<string,long>();
			private readonly Dictionary<string,long> _dictBlockoutTypes=new Dictionary<string,long>();
			private readonly Dictionary<string,long> _dictViews=new Dictionary<string,long>();

			public OpeningCase(JsonElement jsonElement) {
				_jsonElement=jsonElement;
			}

			public string Run() {
				Dictionary<string,long> dictLast=_arrayTables.ToDictionary(x => x,x => PIn.Long(DataCore.GetScalar("SELECT COALESCE(MAX("+x.Split('.')[1]+"),0) FROM "+x.Split('.')[0])));
				try {
					Insert();
					return Search();
				}
				finally {
					foreach(string table in _arrayTables) {
						DataCore.NonQ("DELETE FROM "+table.Split('.')[0]+" WHERE "+table.Split('.')[1]+">"+dictLast[table]);
					}
				}
			}

			private static long Get(Dictionary<string,long> dictionary,string name) {
				return name=="-" ? 0 : dictionary[name];
			}

			private static TimeSpan GetTime(JsonElement jsonElement,string name) {
				string text=GetText(jsonElement,name);
				return text=="-" ? TimeSpan.Zero : TimeSpan.ParseExact(text,"hh\\:mm",CultureInfo.InvariantCulture);
			}

			private static DateTime GetDate(JsonElement jsonElement,string name) {
				return DateTime.ParseExact(GetText(jsonElement,name),"yyyy-MM-dd",CultureInfo.InvariantCulture);
			}

			private void Insert() {
				PrefT.UpdateBool(PrefName.EasyNoClinics,!_jsonElement.TryGetProperty("Clinics",out JsonElement _));
				PrefT.UpdateInt(PrefName.AppointmentSearchBehavior,(int)Enum.Parse<SearchBehaviorCriteria>(GetText(_jsonElement,"AppointmentSearchBehavior")));
				int itemOrder=0;
				foreach(JsonElement clinic in GetItems(_jsonElement,"Clinics")) {
					_dictClinics.Add(clinic.GetString()!,Crud.ClinicCrud.Insert(new Clinic { Description=clinic.GetString(),Abbr=clinic.GetString(),ItemOrder=itemOrder++ }));
				}
				foreach(JsonElement blockoutType in GetItems(_jsonElement,"BlockoutTypes")) {
					_dictBlockoutTypes.Add(GetText(blockoutType,"Name"),Crud.DefCrud.Insert(new Def { Category=DefCat.BlockoutTypes,ItemName=GetText(blockoutType,"Name"),ItemOrder=900+itemOrder++,
						ItemValue=IsTrue(blockoutType,"IsNoSchedule") ? BlockoutType.NoSchedule.GetDescription() : "",IsHidden=IsTrue(blockoutType,"IsHidden") }));
				}
				foreach(JsonElement provider in GetItems(_jsonElement,"Providers")) {
					long provNum=Crud.ProviderCrud.Insert(new Provider { Abbr=GetText(provider,"Name"),LName=GetText(provider,"Name"),FName="",ItemOrder=900+itemOrder++,IsSecondary=IsTrue(provider,"IsHygienist"),
						IsHidden=IsTrue(provider,"IsHidden") });
					_dictProviders.Add(GetText(provider,"Name"),provNum);
					foreach(JsonElement clinic in GetItems(provider,"Clinics")) {//none: every clinic
						Crud.ProviderClinicLinkCrud.Insert(new ProviderClinicLink { ProvNum=provNum,ClinicNum=_dictClinics[clinic.GetString()!] });
					}
				}
				foreach(JsonElement operatory in GetItems(_jsonElement,"Operatories")) {
					_dictOperatories.Add(GetText(operatory,"Name"),Crud.OperatoryCrud.Insert(new Operatory { OpName=GetText(operatory,"Name"),Abbrev=GetText(operatory,"Name"),ItemOrder=900+itemOrder++,
						ProvDentist=Get(_dictProviders,GetText(operatory,"Dentist")),ProvHygienist=Get(_dictProviders,GetText(operatory,"Hygienist")),IsHygiene=IsTrue(operatory,"IsHygiene"),
						ClinicNum=Get(_dictClinics,GetText(operatory,"Clinic")),IsHidden=IsTrue(operatory,"IsHidden") }));
				}
				foreach(JsonElement view in GetItems(_jsonElement,"Views")) {
					long apptViewNum=Crud.ApptViewCrud.Insert(new ApptView { Description=GetText(view,"Name"),ItemOrder=900+itemOrder++ });
					_dictViews.Add(GetText(view,"Name"),apptViewNum);
					foreach(JsonElement operatory in GetItems(view,"Operatories")) {
						Crud.ApptViewItemCrud.Insert(new ApptViewItem { ApptViewNum=apptViewNum,OpNum=_dictOperatories[operatory.GetString()!] });
					}
				}
				foreach(JsonElement schedule in GetItems(_jsonElement,"Schedules")) {
					string employee=GetText(schedule,"Employee");
					long scheduleNum=Crud.ScheduleCrud.Insert(new Schedule { SchedType=Enum.Parse<ScheduleType>(GetText(schedule,"SchedType")),SchedDate=GetDate(schedule,"SchedDate"),
						StartTime=GetTime(schedule,"StartTime"),StopTime=GetTime(schedule,"StopTime"),ProvNum=Get(_dictProviders,GetText(schedule,"Provider")),
						BlockoutType=Get(_dictBlockoutTypes,GetText(schedule,"BlockoutType")),Status=IsTrue(schedule,"IsHoliday") ? SchedStatus.Holiday : SchedStatus.Open,
						EmployeeNum=employee=="-" ? 0 : 1,
						ClinicNum=schedule.TryGetProperty("ClinicNum",out JsonElement clinicNum) ? clinicNum.GetInt64() : Get(_dictClinics,GetText(schedule,"Clinic")),Note="" });
					foreach(JsonElement operatory in GetItems(schedule,"Operatories")) {
						Crud.ScheduleOpCrud.Insert(new ScheduleOp { ScheduleNum=scheduleNum,OperatoryNum=_dictOperatories[operatory.GetString()!] });
					}
				}
				foreach(JsonElement appointment in GetItems(_jsonElement,"Appointments")) {
					InsertAppointment(DateTime.ParseExact(GetText(appointment,"AptDateTime"),"yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture),
						GetText(appointment,"AptStatus")=="-" ? ApptStatus.Scheduled : Enum.Parse<ApptStatus>(GetText(appointment,"AptStatus")),appointment);
				}
				Cache.Refresh(InvalidType.AllLocal);
			}

			private long InsertAppointment(DateTime aptDateTime,ApptStatus apptStatus,JsonElement jsonElement) {
				return Crud.AppointmentCrud.Insert(new Appointment { PatNum=1,AptDateTime=aptDateTime,AptStatus=apptStatus,Pattern=GetText(jsonElement,"Pattern"),Op=Get(_dictOperatories,GetText(jsonElement,"Operatory")),
					ProvNum=Get(_dictProviders,GetText(jsonElement,"Provider")),ProvHyg=Get(_dictProviders,GetText(jsonElement,"Hygienist")),IsHygiene=IsTrue(jsonElement,"IsHygiene"),
					ClinicNum=jsonElement.TryGetProperty("ClinicNum",out JsonElement clinicNum) ? clinicNum.GetInt64() : _dictOperatories.TryGetValue(GetText(jsonElement,"Operatory"),out long opNum) ? Crud.OperatoryCrud.SelectOne(opNum).ClinicNum : 0,
					Note="",ProcDescript="",ProcsColored="" });
			}

			///<summary>As FormApptSearchAdvanced.DoSearch and ControlAppt.DoSearch put the question.</summary>
			private string Search() {
				JsonElement question=_jsonElement.GetProperty("Question");
				long aptNum=GetText(question,"AptDateTime")=="-" ? InsertAppointment(new DateTime(1,1,1),ApptStatus.UnschedList,question)//the one that is to be placed: in no operatory
					: InsertAppointment(DateTime.ParseExact(GetText(question,"AptDateTime"),"yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture),ApptStatus.Scheduled,question);
				DateTime dateStart=GetDate(question,"DateFrom").AddDays(-1);
				DateTime dateEnd=GetDate(question,"DateTo").AddDays(1);
				List<long> listOpNums;
				List<long> listClinicNums=new List<long>();
				if(GetText(question,"View")!="-") {
					List<Operatory> listOperatories=Operatories.GetOperatories(ApptViewItems.GetOpsForView(_dictViews[GetText(question,"View")]),true);
					listOpNums=listOperatories.Select(x => x.OperatoryNum).ToList();
					listClinicNums=listOperatories.Select(x => x.ClinicNum).Distinct().ToList();
				}
				else if(GetText(question,"Clinic")!="-") {
					listClinicNums.Add(_dictClinics[GetText(question,"Clinic")]);
					listOpNums=Operatories.GetOpsForClinic(listClinicNums[0]).Select(x => x.OperatoryNum).ToList();
				}
				else {
					listOpNums=Operatories.GetDeepCopy(true).Select(x => x.OperatoryNum).ToList();
				}
				List<long> listProvNums=GetItems(question,"Providers").Select(x => _dictProviders[x.GetString()!]).ToList();
				List<long> listDefNumsBlockout=GetItems(question,"BlockoutTypes").Select(x => _dictBlockoutTypes[x.GetString()!]).ToList();
				TimeSpan timeSpanBefore=GetTime(question,"StartsBefore");
				TimeSpan timeSpanAfter=GetTime(question,"StartsAfter");
				int count=question.GetProperty("MaxResults").GetInt32();
				List<ScheduleOpening> listScheduleOpenings;
				if(GetText(question,"Window")=="Schedule") {
					listScheduleOpenings=ApptSearch.GetSearchResultsForBlockouts(aptNum,dateStart,dateEnd,listProvNums,listOpNums,listClinicNums,timeSpanBefore,timeSpanAfter,
						listDefNumsBlockout,dateCount:count,isForMakeRecall:IsTrue(question,"IsForRecall"),isAnyOfTypes:true);
				}
				else if(listDefNumsBlockout.Count>0) {
					listProvNums.Insert(0,0);
					listScheduleOpenings=ApptSearch.GetSearchResultsForBlockouts(aptNum,dateStart,dateEnd,listProvNums,listOpNums,listClinicNums,timeSpanBefore,timeSpanAfter,listDefNumsBlockout,dateCount:count);
				}
				else {
					listScheduleOpenings=ApptSearch.GetSearchResults(aptNum,dateStart,dateEnd,listProvNums,listOpNums,listClinicNums,timeSpanBefore,timeSpanAfter,new List<long> { 0 },resultCount:count);
				}
				return string.Join("; ",listScheduleOpenings.Select(x => x.DateTimeAvail.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture)+" "+GetName(_dictOperatories,x.OpNum)+" "+GetName(_dictProviders,x.ProvNum)+" "
					+GetName(_dictBlockoutTypes,x.BlockoutDefNum)));
			}

			private static string GetName(Dictionary<string,long> dictionary,long key) {
				return key==0 ? "-" : dictionary.Single(x => x.Value==key).Key;
			}
		}
	}
}
