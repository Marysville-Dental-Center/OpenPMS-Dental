using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public class ApptSearch {
		/// <summary>Gets a list of openings for the selected providers, then gets a list of openings for the selected blockouts. Will 
		/// then compare the lists and return results where the DateTime exists is both the list for the providers and the blockouts.</summary>
		public static List<ScheduleOpening> GetSearchResultsForBlockoutAndProvider(List<long> listProvNums,long apptNum,DateTime startDate,DateTime endDate,
			List<long> listOpNums,List<long> listClinicNums,TimeSpan timeBefore,TimeSpan timeAfter,List<long> listBlockoutTypes,int resultCount=10) 
		{
			Meth.NoCheckMiddleTierRole();
			List<ScheduleOpening> listOpenings=new List<ScheduleOpening>();
			//searching for intersection of provider and blockout type. Search needs to be handled differently. 
			List<long> listProvs=listProvNums.FindAll(x => x!=0);//list of providers (excluding the blockout provNum 0)
			List<ScheduleOpening> listOpeningsForProvs=new List<ScheduleOpening>();
			List<ScheduleOpening> listOpeningForBlockout=new List<ScheduleOpening>();
			//list of all openings for the given providers. 
			listOpeningsForProvs=GetSearchResults(apptNum,startDate,endDate,listProvs,listOpNums,listClinicNums,timeBefore,timeAfter,
				hasProvAndBlockout:true).OrderBy(x => x.DateTimeAvail).ToList();
			listOpeningsForProvs.RemoveAll(x => x.ProvNum==0);//blockouts should not be in the list when comparing. 
			//list of all openings for the given blockouts - list of providers is just provNum 0 for blockout purposes.
			listOpeningForBlockout=GetSearchResults(apptNum,startDate,endDate,new List<long>() {0},listOpNums,listClinicNums,timeBefore,
				timeAfter,listBlockoutTypes,true).OrderBy(x => x.DateTimeAvail).ToList();
			HashSet<HItem> hashSetHItems=new HashSet<HItem>();
			for(int i=0;i<listOpeningForBlockout.Count;i++) {
				HItem hItem=new HItem();
				hItem.DateTimeAvailable=listOpeningForBlockout[i].DateTimeAvail;
				hItem.OpNum=listOpeningForBlockout[i].OpNum;
				hItem.ClinicNum=listOpeningForBlockout[i].ClinicNum;
				hashSetHItems.Add(hItem);//silently fails if duplicate, which is exactly what we want.
			}
			//Get the first DateTime,OpNum,Clinic combo that are present in both the provider and blockout openings.
			Dictionary<DateTime,List<ScheduleOpening>> dictOpeningsByDate=listOpeningsForProvs
				.Where(x => hashSetHItems.Contains(new HItem{DateTimeAvailable=x.DateTimeAvail,ClinicNum=x.ClinicNum,OpNum=x.OpNum}))
				.GroupBy(x => x.DateTimeAvail.Date)
				.ToDictionary(x => x.Key,x => x.ToList());
			//Only return one opening per day and limit the results by resultCount that was passed in.
			foreach(DateTime dateKey in dictOpeningsByDate.Keys) {
				listOpenings.Add(dictOpeningsByDate[dateKey].First());
				if(listOpenings.Count>=resultCount) {
					break;
				}
			}
			return listOpenings;
		}

		///<summary>Advanced Appointment Search with one or more blockout types (Open Dental 26.2, port P262-APPT). For every date, the first opening
		///in each selected blockout type that has one that date, so a date can have one row per blockout type (ScheduleOpening.BlockoutDefNum says
		///which). Stops after dateCount dates that have a row. With providers (non-zero ProvNums in listProvNums) an opening must also be open for one
		///of them in the same operatory at the same time, as GetSearchResultsForBlockoutAndProvider does for one type; without, it is an opening in
		///the blockout alone, as GetSearchResults does for one type. For one blockout type it returns exactly what those two methods return. Rows
		///are ordered by date, time and the blockout types' order in their definition list. The data is read once for all the types.
		///isAnyOfTypes: for an appointment type that is meant for these blockout types: the first opening of the day in any of them, which may begin in one and end in the next. The row names no type.</summary>
		public static List<ScheduleOpening> GetSearchResultsForBlockouts(long aptNum,DateTime dateStart,DateTime dateEnd,List<long> listProvNums,
			List<long> listOpNums,List<long> listClinicNums,TimeSpan beforeTime,TimeSpan afterTime,List<long> listBlockoutTypes,int dateCount=15,bool isForMakeRecall=false,
			bool isAnyOfTypes=false)
		{
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ScheduleOpening>>(MethodBase.GetCurrentMethod(),aptNum,dateStart,dateEnd,listProvNums,listOpNums,listClinicNums,
					beforeTime,afterTime,listBlockoutTypes,dateCount,isForMakeRecall,isAnyOfTypes);
			}
			List<long> listProvs=(listProvNums??new List<long>()).FindAll(x => x!=0).Distinct().ToList();
			List<long> listBlockoutDefNums=(listBlockoutTypes??new List<long>()).FindAll(x => x!=0).Distinct().ToList();
			if(listBlockoutDefNums.Count==0) {//Not a blockout search.
				return GetSearchResults(aptNum,dateStart,dateEnd,listProvs,listOpNums,listClinicNums,beforeTime,afterTime,resultCount:dateCount,isForMakeRecall:isForMakeRecall);
			}
			//Blockout types in the order of their definition list, for the order of the rows within a time.
			List<long> listDefNumsOrdered=Defs.GetDefsForCategory(DefCat.BlockoutTypes).Select(x => x.DefNum).ToList();
			listBlockoutDefNums=listBlockoutDefNums.OrderBy(x => listDefNumsOrdered.Contains(x) ? listDefNumsOrdered.IndexOf(x) : int.MaxValue)
				.ThenBy(x => x).ToList();
			//As GetSearchResults: no "starting before" time means any time of day.
			TimeSpan beforeTimeSearch=beforeTime;
			if(beforeTimeSearch==TimeSpan.FromSeconds(0)) {
				beforeTimeSearch=TimeSpan.FromHours(25);
			}
			SearchBehaviorCriteria searchType=(SearchBehaviorCriteria)PrefC.GetInt(PrefName.AppointmentSearchBehavior);
			List<ScheduleOpening> listOpeningsForProvs=null;
			ApptSearchData dataForProvs=null;
			if(listProvs.Count>0 && searchType==SearchBehaviorCriteria.ProviderTime) {
				//The openings name no operatory, so whether a provider can be in a blockout of the type is looked at with their hours.
				dataForProvs=GetDataForSearch(aptNum,dateStart,dateEnd,new List<long>(listProvs),listOpNums,listClinicNums,new List<long>() { 0 },isForMakeRecall:isForMakeRecall);
			}
			else if(listProvs.Count>0) {
				//Every opening of the providers, as GetSearchResultsForBlockoutAndProvider gets them (independent of the blockout types).
				listOpeningsForProvs=GetSearchResults(aptNum,dateStart,dateEnd,listProvs,listOpNums,listClinicNums,beforeTime,afterTime,
					hasProvAndBlockout:true,isForMakeRecall:isForMakeRecall).OrderBy(x => x.DateTimeAvail).ToList();
				listOpeningsForProvs.RemoveAll(x => x.ProvNum==0);
			}
			//One read for every selected type; each type is then searched on its own share of it (GetDataForBlockoutTypes), as if read alone.
			List<long> listProvNumsBlockout=new List<long>() { 0 };//The provider of a blockout is 0.
			ApptSearchData data=GetDataForSearch(aptNum,dateStart,dateEnd,listProvNumsBlockout,listOpNums,listClinicNums,
				new List<long>(listBlockoutDefNums));
			List<ScheduleOpening> listOpenings=new List<ScheduleOpening>();
			if(data.AppointmentToAdd==null) {//The appointment was deleted after the search started.
				return listOpenings;
			}
			List<List<long>> listGroupsOfTypes=isAnyOfTypes ? new List<List<long>>() { listBlockoutDefNums } : listBlockoutDefNums.Select(x => new List<long>() { x }).ToList();
			List<ApptSearchData> listDataByGroup=listGroupsOfTypes.Select(x => GetDataForBlockoutTypes(data,x)).ToList();
			//The dates to look at: every date of the range, or with providers only the dates on which a provider has an opening.
			List<DateTime> listDates=new List<DateTime>();
			if(listOpeningsForProvs==null) {
				for(DateTime date=data.DateEvaluating.Date;date<dateEnd;date=date.AddDays(1)) {
					listDates.Add(date);
				}
			}
			else {
				listDates=listOpeningsForProvs.Select(x => x.DateTimeAvail.Date).Distinct().OrderBy(x => x).ToList();
			}
			int countDates=0;
			for(int d=0;d<listDates.Count && countDates<dateCount;d++) {
				DateTime date=listDates[d];
				List<ScheduleOpening> listOpeningsForDate=new List<ScheduleOpening>();
				for(int t=0;t<listGroupsOfTypes.Count;t++) {
					List<ScheduleOpening> listPotential;
					if(dataForProvs==null) {
						listPotential=GetProvAndOpAvailabilityHelper(listProvNumsBlockout,date,listDataByGroup[t],searchType,listOpNums,listGroupsOfTypes[t]);
					}
					else if(listDataByGroup[t].ListSchedules.Exists(x => listGroupsOfTypes[t].Contains(x.BlockoutType) && x.SchedDate.Date==date)) {
						listPotential=GetProvAndOpAvailabilityHelper(listProvs,date,dataForProvs,searchType,listOpNums,new List<long>() { 0 },listDataByGroup[t]);
					}
					else {
						continue;//none of this type on that day
					}
					ScheduleOpening scheduleOpening=null;
					if(listOpeningsForProvs==null) {
						//The first opening of the day in this blockout type (GetSearchResults).
						scheduleOpening=AddTimeToSearchResultsHelper(listPotential,beforeTimeSearch,afterTime);
					}
					else {
						//The first provider opening of the day at a time and operatory this blockout type has open (GetSearchResultsForBlockoutAndProvider).
						HashSet<HItem> hashSetHItems=new HashSet<HItem>();
						List<ScheduleOpening> listOpeningsBlockout=AddTimesToSearchResultsHelper(listPotential,beforeTimeSearch,afterTime);
						for(int i=0;i<listOpeningsBlockout.Count;i++) {
							hashSetHItems.Add(new HItem { DateTimeAvailable=listOpeningsBlockout[i].DateTimeAvail,OpNum=listOpeningsBlockout[i].OpNum,
								ClinicNum=listOpeningsBlockout[i].ClinicNum });
						}
						ScheduleOpening scheduleOpeningProv=listOpeningsForProvs.FirstOrDefault(x => x.DateTimeAvail.Date==date
							&& hashSetHItems.Contains(new HItem { DateTimeAvailable=x.DateTimeAvail,OpNum=x.OpNum,ClinicNum=x.ClinicNum }));
						if(scheduleOpeningProv!=null) {
							//A copy, so the same provider opening can be the row of two blockout types.
							scheduleOpening=new ScheduleOpening { DateTimeAvail=scheduleOpeningProv.DateTimeAvail,ProvNum=scheduleOpeningProv.ProvNum,
								ClinicNum=scheduleOpeningProv.ClinicNum,OpNum=scheduleOpeningProv.OpNum };
						}
					}
					if(scheduleOpening==null) {
						continue;
					}
					scheduleOpening.BlockoutDefNum=isAnyOfTypes ? 0 : listGroupsOfTypes[t][0];
					listOpeningsForDate.Add(scheduleOpening);
				}
				if(listOpeningsForDate.Count==0) {
					continue;
				}
				//Stable sort: within one time, the rows keep the order of the blockout types.
				listOpenings.AddRange(listOpeningsForDate.OrderBy(x => x.DateTimeAvail));
				countDates++;
			}
			return listOpenings;
		}

		///<summary>The share of data that a search for these blockout types (one, but for isAnyOfTypes) would have read: the same appointments and provider schedules, and of the
		///blockouts only those of these types (the read for several types holds the blockouts of all of them, and a blockout of another selected type
		///must neither count as an opening of this one nor block it).</summary>
		private static ApptSearchData GetDataForBlockoutTypes(ApptSearchData data,List<long> listBlockoutDefNums) {
			Meth.NoCheckMiddleTierRole();
			ApptSearchData dataForType=new ApptSearchData();
			dataForType.DateEvaluating=data.DateEvaluating;
			dataForType.AppointmentToAdd=data.AppointmentToAdd;
			dataForType.ListAppointments=data.ListAppointments;
			dataForType.ListHolidays=data.ListHolidays;
			//A read for one type returns schedules of that blockout type and schedules without a blockout type (provider schedules).
			dataForType.ListSchedules=data.ListSchedules.FindAll(x => x.BlockoutType==0 || listBlockoutDefNums.Contains(x.BlockoutType));
			HashSet<long> hashSetScheduleNums=new HashSet<long>(dataForType.ListSchedules.Select(x => x.ScheduleNum));
			//A copy: the search removes operatories from this list as it goes.
			dataForType.ListSchedOps=data.ListSchedOps.FindAll(x => hashSetScheduleNums.Contains(x.ScheduleNum));
			return dataForType;
		}

		[Serializable]
		private class HItem {
			public DateTime DateTimeAvailable=DateTime.MinValue;
			public long OpNum=0;
			public long ClinicNum=0;

			public override bool Equals(object obj) {
				HItem hItem=obj as HItem;
				if(hItem==null) {
					return false;
				}
				return (DateTimeAvailable.Equals(hItem.DateTimeAvailable) && OpNum==hItem.OpNum && ClinicNum==hItem.ClinicNum);
			}

			public override int GetHashCode() {
				int retval=486187739;//Arbitrary prime number
				int prime=104743;
				unchecked {//Overflow is fine, just wrap around
					retval+=DateTimeAvailable.GetHashCode()+prime*retval;
					retval+=OpNum.GetHashCode()+prime*retval;
					retval+=ClinicNum.GetHashCode()+prime*retval;
					return retval;
				}
			}
		}

		///<summary>Gets time availability for appointment searching. Moved to business layer for unit tests.
		///Returns the first available time slots for each of the next 10 available days.  This means there will only be one time slot per day and
		///that time slot will always be the first available time slot within that day regardless of additional time slots being available.
		///resultCount defaults to preserve old functionalityThe UI only holds 10 but this could be changed.</summary>
		public static List<ScheduleOpening> GetSearchResults(long aptNum,DateTime dateStart,DateTime dateEnd,List<long> listProvNums,List<long> listOpNums
			,List<long> listClinicNums,TimeSpan beforeTime,TimeSpan afterTime,List<long> listBlockoutTypes=null,bool hasProvAndBlockout=false,int resultCount=10,bool isForMakeRecall=false) 
		{ 
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {//No call to db but designed to save middle tier trips.
				return Meth.GetObject<List<ScheduleOpening>>(MethodBase.GetCurrentMethod(),aptNum,dateStart,dateEnd,listProvNums,listOpNums,listClinicNums
					,beforeTime,afterTime,listBlockoutTypes,hasProvAndBlockout,resultCount,isForMakeRecall);
			}
			if(listBlockoutTypes is null) {
				listBlockoutTypes=new List<long>(){0};
			}
			//if they didn't set a before time, set it to a large timespan so that we can use the same logic for checking appointment times.
			if(beforeTime==TimeSpan.FromSeconds(0)) {
				beforeTime=TimeSpan.FromHours(25);//bigger than any time of day.
			}
			ApptSearchData data=GetDataForSearch(aptNum,dateStart,dateEnd,listProvNums,listOpNums,listClinicNums,listBlockoutTypes,isForMakeRecall:isForMakeRecall);
			List<ScheduleOpening> retVal=new List<ScheduleOpening>();
			if(data.AppointmentToAdd==null) {//appointment was deleted after clicking search. 
				return retVal;
			}
			DateTime dateEvaluating=data.DateEvaluating;
			SearchBehaviorCriteria searchType=(SearchBehaviorCriteria)PrefC.GetInt(PrefName.AppointmentSearchBehavior);
			if(hasProvAndBlockout) {//searching for intersection of providers and blockouts get as many results as possible.
				while(dateEvaluating < dateEnd) {
					List<ScheduleOpening> listPotentialTimeAvailable=GetProvAndOpAvailabilityHelper(listProvNums,dateEvaluating,data,searchType,listOpNums
						,listBlockoutTypes);
					//At this point listPotentialTimeAvailable is already filtered and only contains appt times that match both provider time and operatory time. 
					List<ScheduleOpening> listOpeningsForEntireDay=AddTimesToSearchResultsHelper(listPotentialTimeAvailable,beforeTime,afterTime);
					retVal.AddRange(listOpeningsForEntireDay);
					dateEvaluating=dateEvaluating.AddDays(1);
				}
			}
			else {
				while(retVal.Count < resultCount && dateEvaluating < dateEnd) {
					List<ScheduleOpening> listPotentialTimeAvailable=GetProvAndOpAvailabilityHelper(listProvNums,dateEvaluating,data,searchType,listOpNums
						,listBlockoutTypes);
					//At this point listPotentialTimeAvailable is already filtered and only contains appt times that match both provider time and operatory time. 
					ScheduleOpening firstOpeningForDay=AddTimeToSearchResultsHelper(listPotentialTimeAvailable,beforeTime,afterTime);
					if(firstOpeningForDay!=null) {
						retVal.Add(firstOpeningForDay);
					}
					dateEvaluating=dateEvaluating.AddDays(1);
				}
			}
			return retVal;
		}

		///<param name="dataOfBlockoutType">By provider time only: the openings are to be in these blockouts. Null: in any or none.</param>
		private static List<ScheduleOpening> GetProvAndOpAvailabilityHelper(List<long> listProvNums,DateTime dateEvaluating,ApptSearchData data,
			SearchBehaviorCriteria searchType,List<long> listOpNums,List<long> listBlockoutTypes,ApptSearchData dataOfBlockoutType=null) 
		{
			Meth.NoCheckMiddleTierRole();
			List<ScheduleOpening> listPotentialTimeAvailable=new List<ScheduleOpening>();//create or clear
			if(data.ListHolidays.Exists(x => x.SchedDate.Date==dateEvaluating.Date && x.ClinicNum==0)) {
				return listPotentialTimeAvailable;//a holiday of the practice closes the day, whatever hours stand on it
			}
			List<Operatory> listOperatories=Operatories.GetWhere(x => listOpNums.Contains(x.OperatoryNum));
			//The holiday of a clinic closes its operatories.
			List<long> listOpNumsHoliday=listOperatories.FindAll(x => data.ListHolidays.Exists(y => y.SchedDate.Date==dateEvaluating.Date && y.ClinicNum==x.ClinicNum)).Select(x => x.OperatoryNum).ToList();
			//Providers---------------------------------------------------------------------------------------------------------------
			List<ApptSearchProviderSchedule> listProvScheds=new List<ApptSearchProviderSchedule>();//Provider Bar, ProviderSched Bar, Date and Provider
			listProvScheds=Appointments.GetProviderScheduleForProvidersAndDate(listProvNums,dateEvaluating,data.ListSchedules,data.ListAppointments);
			if(searchType==SearchBehaviorCriteria.ProviderTime) {//Fill the time the provider is available
				Dictionary<long,bool[]> dictTimesClosed=listProvNums.Distinct().ToDictionary(x => x,x => GetTimesClosed(x,dateEvaluating,data,listOperatories,listOpNumsHoliday,dataOfBlockoutType));
				listPotentialTimeAvailable=FillProviderTimeHelper(listProvScheds,data.AppointmentToAdd,dateEvaluating,listBlockoutTypes,dictTimesClosed);
			}
			//Handle Operatories -----------------------------------------------------------------------------------------------------
			if(searchType==SearchBehaviorCriteria.ProviderTimeOperatory) {//Fill the time the prov and op are available
				List<ApptSearchOperatorySchedule> listOpScheds=new List<ApptSearchOperatorySchedule>();//filtered based on SearchType
				listOpScheds=GetAllForDate(dateEvaluating,data.ListSchedules,data.ListAppointments,data.ListSchedOps,listOpNums,listProvNums,listBlockoutTypes);
				foreach(ApptSearchOperatorySchedule apptSearchOperatorySchedule in listOpScheds.FindAll(x => listOpNumsHoliday.Contains(x.OperatoryNum))) {
					Array.Fill(apptSearchOperatorySchedule.IsOpAvailable,false);
				}
				listPotentialTimeAvailable=FillOperatoryTime(listOpScheds,listProvScheds,data.AppointmentToAdd,dateEvaluating,listProvNums,listBlockoutTypes
					,data.ListSchedOps,data.ListSchedules);
			}
			return listPotentialTimeAvailable;
		}

		///<summary>By provider time alone, where an opening names no operatory: for each 5 minutes of the day, whether every operatory in which the provider can be then is closed, by a blockout on which
		///nothing may be scheduled or by a holiday of its clinic. Those are the operatories searched that the hours of that time name; for hours that name none or only operatories that are not searched (for a recall), the provider's own among them, and all
		///of them when none of the provider's own is. dataOfBlockoutType: one without a blockout of that type is closed too. provNum 0: the operatories of the blockouts looked for.</summary>
		private static bool[] GetTimesClosed(long provNum,DateTime date,ApptSearchData data,List<Operatory> listOperatories,List<long> listOpNumsHoliday,ApptSearchData dataOfBlockoutType) {
			Meth.NoCheckMiddleTierRole();
			List<long> listOpNumsAll=listOperatories.Select(x => x.OperatoryNum).ToList();
			List<long> listOpNumsOwn=listOperatories.FindAll(x => provNum!=0 && (x.ProvDentist==provNum || x.ProvHygienist==provNum)).Select(x => x.OperatoryNum).ToList();
			if(listOpNumsOwn.Count==0) {
				listOpNumsOwn=listOpNumsAll;
			}
			List<long> listDefNumsNoSchedule=Defs.GetDefsForCategory(DefCat.BlockoutTypes,true).FindAll(x => x.ItemValue.Contains(BlockoutType.NoSchedule.GetDescription())).Select(x => x.DefNum).ToList();
			List<Schedule> listSchedulesDay=data.ListSchedules.FindAll(x => x.SchedDate.Date==date.Date);
			List<Schedule> listSchedulesNoSchedule=listSchedulesDay.FindAll(x => x.SchedType==ScheduleType.Blockout && listDefNumsNoSchedule.Contains(x.BlockoutType));
			List<Schedule> listSchedulesOfType=dataOfBlockoutType?.ListSchedules.FindAll(x => x.SchedDate.Date==date.Date && x.SchedType==ScheduleType.Blockout);
			List<Schedule> listSchedulesPlaces=listSchedulesDay.FindAll(x => x.ProvNum==provNum && (provNum!=0 || x.SchedType==ScheduleType.Blockout));
			bool[] arrayClosed=new bool[288];
			if(listOpNumsHoliday.Count==0 && listSchedulesNoSchedule.Count==0 && listSchedulesOfType==null) {
				return arrayClosed;
			}
			for(int i=0;i<arrayClosed.Length;i++) {
				TimeSpan time=TimeSpan.FromMinutes(i*5);
				bool IsNow(Schedule schedule) => schedule.StartTime<time+TimeSpan.FromMinutes(5) && schedule.StopTime>time;
				HashSet<long> hashSetOpNums=new HashSet<long>();
				foreach(Schedule schedule in listSchedulesPlaces.FindAll(IsNow)) {
					List<long> listOpNumsNamed=schedule.Ops.FindAll(x => listOpNumsAll.Contains(x));
					hashSetOpNums.UnionWith(listOpNumsNamed.Count>0 ? listOpNumsNamed : listOpNumsOwn);
				}
				arrayClosed[i]=hashSetOpNums.All(x => listOpNumsHoliday.Contains(x) || listSchedulesNoSchedule.Exists(y => IsNow(y) && y.Ops.Contains(x))
					|| (listSchedulesOfType!=null && !listSchedulesOfType.Exists(y => IsNow(y) && y.Ops.Contains(x))));
			}
			return arrayClosed;
		}

		///<summary>Returns the first ScheduleOpening that falls before or after the times passed in.  Returns null if none found.</summary>
		private static ScheduleOpening AddTimeToSearchResultsHelper(List<ScheduleOpening> listApptTimeForBehavior,TimeSpan beforeTime,TimeSpan afterTime)	{
			Meth.NoCheckMiddleTierRole();
			ScheduleOpening firstAvailability=null;
			listApptTimeForBehavior=listApptTimeForBehavior.OrderBy(x => x.DateTimeAvail).ToList();
			for(int i=0;i<listApptTimeForBehavior.Count;i++) {
				if(listApptTimeForBehavior[i].DateTimeAvail.TimeOfDay>beforeTime || listApptTimeForBehavior[i].DateTimeAvail.TimeOfDay<afterTime) {
					continue;
				}
				firstAvailability=listApptTimeForBehavior[i];//add one for this day (only want one time per day).
				break;
			}
			return firstAvailability;
		}

		/// <summary>Used specifically when searching for provider schedules with blockouts. We need to get a list so we can check if the 
		/// provider shedule and blockout schedule have any matching times during the entire day since their availabilities may not line up as the first
		/// possible for the day.</summary>
		private static List<ScheduleOpening> AddTimesToSearchResultsHelper(List<ScheduleOpening> listApptTimeForBehavior,TimeSpan beforeTime
			,TimeSpan afterTime) 
		{
			Meth.NoCheckMiddleTierRole();
			List<ScheduleOpening> listAvailability=new List<ScheduleOpening>();
			for(int i=0;i<listApptTimeForBehavior.Count;i++) {
				if(listApptTimeForBehavior[i].DateTimeAvail.TimeOfDay>beforeTime || listApptTimeForBehavior[i].DateTimeAvail.TimeOfDay<afterTime) {
					continue;
				}
				listAvailability.Add(listApptTimeForBehavior[i]);
			}
			return listAvailability;
		}

		///<summary>Gets the data necessary from the database to run the appointment search logic.</summary>
		public static ApptSearchData GetDataForSearch(long aptNum,DateTime dateAfter,DateTime dateBefore,List<long> listProvNums,List<long> listOpNums
			,List<long> listClinicNums,List<long> listBlockoutTypes, bool isForMakeRecall=false) 
		{
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<ApptSearchData>(MethodBase.GetCurrentMethod(),aptNum,dateAfter,dateBefore,listProvNums,listOpNums,listClinicNums
					,listBlockoutTypes,isForMakeRecall);
			}
			ApptSearchData data=new ApptSearchData();
			data.DateEvaluating=dateAfter.AddDays(1);
			data.AppointmentToAdd=Appointments.GetOneApt(aptNum);
			data.ListSchedules=Schedules.GetSchedulesForAppointmentSearch(data.DateEvaluating,dateBefore,listClinicNums,listOpNums
				,listProvNums,listBlockoutTypes,isForMakeRecall: isForMakeRecall);
			//Get all appointments that exist in the operaotries we will be searching to find an opening, not just for provider we're looking for
			//so we can get conflicts when multiple provs work in a single operaotry.  
			//Of these operatories whatever clinic the appointment itself names: an old one can have none, or one from before clinics were turned off, and its time is taken all the same.
			//And all appointments of the providers, wherever they are: who is busy in another operatory or clinic is not free here. The appointment that is to be placed takes nothing itself.
			data.ListAppointments=Appointments.GetForPeriodList(data.DateEvaluating,dateBefore,listOpNums,new List<long>(),listProvNums).FindAll(x => x.AptNum!=aptNum);
			data.ListHolidays=Schedules.GetAllHolidaysForDateRange(data.DateEvaluating,dateBefore,includePNotes:true,includeCNotes:PrefC.HasClinicsEnabled,clinicNum:0);
			data.ListSchedOps=ScheduleOps.GetForSchedList(data.ListSchedules,listOpNums);//ops filter for case when a prov is scheduled in multiple ops
			return data;
		}

		///<summary>Searches through provider time relative to the appointment time to mark if provider is available.
		///Helper method for GetSearchResults.Fills prov availability for the given day.</summary>
		private static List<ScheduleOpening> FillProviderTimeHelper(List<ApptSearchProviderSchedule> listProvScheds,Appointment appointmentToAdd
			,DateTime dayEvaluating,List<long> listBlockoutTypes,Dictionary<long,bool[]> dictTimesClosed) 
		{
			Meth.NoCheckMiddleTierRole();
			List<ScheduleOpening> listPotentialProvApptTime=new List<ScheduleOpening>();//clear or create
			if(listProvScheds==null || appointmentToAdd==null) {
				return listPotentialProvApptTime;
			}
			foreach(ApptSearchProviderSchedule providerSchedule in listProvScheds) {
				for(int j=0;j<288;j++) {//search every 5 minute increment per day
					//listBlockoutTypes should always have at least one value. 0 as the sole listBlockoutTypes value means we are not searching for blockouts, so we only want provider schedules
					bool isProviderSchedulesOnly=(providerSchedule.ProviderNum==0 && listBlockoutTypes[0]==0);
					if(j+appointmentToAdd.Pattern.Length>288) {//skip if appointment length spans over a 24 hour period.
						break;
					}
					if(listPotentialProvApptTime.Select(x => x.DateTimeAvail).Contains(dayEvaluating.AddMinutes(j*5))) {
						continue;//skip if provider isn't available in this 5 min increment
					}
					bool addDateTime=true;
					for(int k=0;k<appointmentToAdd.Pattern.Length;k++) {
						if((providerSchedule.IsProvAvailable[j+k]==false && appointmentToAdd.Pattern[k]=='X') || providerSchedule.IsProvScheduled[j+k]==false
							|| dictTimesClosed[providerSchedule.ProviderNum][j+k] || isProviderSchedulesOnly)
						{
							addDateTime=false;
							break;
						}
					}
					if(addDateTime) {
						listPotentialProvApptTime.Add(new ScheduleOpening 
						{
							DateTimeAvail=dayEvaluating.AddMinutes(j*5),
							ProvNum=providerSchedule.ProviderNum
						});
					}
				}
			}
			return listPotentialProvApptTime;
		}

		///<summary>Searches through operatory time relative to the appointment time to mark if operatory has availability. 
		///Helper method for GetSearchResults.</summary>
		private static List<ScheduleOpening> FillOperatoryTime(List<ApptSearchOperatorySchedule> listApptSearchOperatorySchedules,List<ApptSearchProviderSchedule> listApptSearchProviderSchedules
			,Appointment appointmentToAdd,DateTime dateEvaluating,List<long> listProvNums,List<long> listBlockoutTypes,List<ScheduleOp> listScheduleOps,List<Schedule> listSchedules) 
		{
			Meth.NoCheckMiddleTierRole();
			List<ScheduleOpening> listScheduleOpenings=new List<ScheduleOpening>();//create or clear 
			//When each provider has hours in each operatory (0: when it has a blockout), once for the day.
			Dictionary<(long provNum,long opNum),bool[]> dictHoursInOp=new Dictionary<(long provNum,long opNum),bool[]>();
			for(int i=0;i<288;i++) {//search every 5 minute increment per day
				if(i+appointmentToAdd.Pattern.Length>288) {//skip if appointment would span across midnight
					break;
				}
				foreach(ApptSearchOperatorySchedule apptSearchOperatorySchedule in listApptSearchOperatorySchedules) {
					bool doAddDateTime=true;
					for(int k=0;k<appointmentToAdd.Pattern.Length;k++) {//check appointment against operatories
						if(apptSearchOperatorySchedule.IsOpAvailable[i+k]==false) {
							doAddDateTime=false;
							break;
						}
					}
					if(!doAddDateTime){
						continue;
					}
					//check appointment against providers available for the given operatory
					bool isProvAvailable=false;
					long provNumAvail=0;
					for(int k=0;k<listProvNums.Count;k++) {
						if(!apptSearchOperatorySchedule.ProviderNums.Contains(listProvNums[k])) {
							continue;
						}
						isProvAvailable=true;
						provNumAvail=listApptSearchProviderSchedules[k].ProviderNum;
						if(!dictHoursInOp.TryGetValue((provNumAvail,apptSearchOperatorySchedule.OperatoryNum),out bool[] arrayHoursInOp)) {
							arrayHoursInOp=GetHoursInOp(provNumAvail,apptSearchOperatorySchedule.OperatoryNum,dateEvaluating,listSchedules,listScheduleOps);
							dictHoursInOp.Add((provNumAvail,apptSearchOperatorySchedule.OperatoryNum),arrayHoursInOp);
						}
						for(int m=0;m<appointmentToAdd.Pattern.Length;m++) {
							//If provider is not available, and the appointment has an "X" for provider time at this spot in the pattern
							//OR provider is not scheduled to work
							//OR current schedule is a blockout, while we're not considering blockouts
							//OR the provider's hours, or the blockout, are in another operatory at this time: looked at for the whole appointment, not only for its start
							if((listApptSearchProviderSchedules[k].IsProvAvailable[i+m]==false && appointmentToAdd.Pattern[m]=='X') 
								|| listApptSearchProviderSchedules[k].IsProvScheduled[i+m]==false
								|| listApptSearchProviderSchedules[k].ProviderNum==0 && listBlockoutTypes[0]==0
								|| !arrayHoursInOp[i+m])
							{
								isProvAvailable=false;
								break;
							}
						}
						if(isProvAvailable) {//found a provider with an available time and operatory
							break;
						}
					}
					if(isProvAvailable) {
						DateTime timeOpeningStart=dateEvaluating.AddMinutes(i*5);
						listScheduleOpenings.Add(new ScheduleOpening {DateTimeAvail=timeOpeningStart,ProvNum=provNumAvail
							,OpNum=apptSearchOperatorySchedule.OperatoryNum });
					}
				}
			}
			return listScheduleOpenings;
		}

		///<summary>For each 5 minutes of the day, whether the provider has hours that count in this operatory: those that name it, or none. provNum 0: whether a blockout is in it.
		///The end of the hours is not part of them.</summary>
		private static bool[] GetHoursInOp(long provNum,long opNum,DateTime date,List<Schedule> listSchedules,List<ScheduleOp> listScheduleOps) {
			Meth.NoCheckMiddleTierRole();
			bool[] arrayHours=new bool[288];
			foreach(Schedule schedule in listSchedules.FindAll(x => x.ProvNum==provNum && x.SchedDate.Date==date.Date)) {
				if(provNum==0 ? !listScheduleOps.Exists(x => x.ScheduleNum==schedule.ScheduleNum && x.OperatoryNum==opNum) : schedule.Ops.Count>0 && !schedule.Ops.Contains(opNum)) {
					continue;
				}
				for(int i=0;i<arrayHours.Length;i++) {
					arrayHours[i]=arrayHours[i] || (schedule.StartTime<=TimeSpan.FromMinutes(i*5) && schedule.StopTime>TimeSpan.FromMinutes(i*5));
				}
			}
			return arrayHours;
		}

		///<summary>Get all provider operatory availabilities for passed in data.</summary>
		private static List<ApptSearchOperatorySchedule> GetAllForDate(DateTime scheduleDate,List<Schedule> listSchedules
			,List<Appointment> listAppointments,List<ScheduleOp> listSchedOps,List<long> listOpNums,List<long> listProvNums,List<long> listBlockoutTypes) 
		{
			Meth.NoCheckMiddleTierRole();
			List<ApptSearchOperatorySchedule> listOpScheds=new List<ApptSearchOperatorySchedule>();
			List<Operatory> listOps=Operatories.GetWhere(x => listOpNums.Contains(x.OperatoryNum));
			//Remove any ScheduleOps that are not related to the operatories passed in.
			listSchedOps.RemoveAll(x => !listOpNums.Contains(x.OperatoryNum));
			//Create dictionaries that are comprised of every operatory in question and will keep track of all ProviderNums for specific scenarios.
			Dictionary<long,List<long>> dictProvNumsInOpsBySched=listOps.ToDictionary(x => x.OperatoryNum,x => new List<long>());
			Dictionary<long,List<long>> dictProvNumsInOpsByOp=listOps.ToDictionary(x => x.OperatoryNum,
				x => new List<long>() { x.ProvDentist,x.ProvHygienist });//Could be a list of two 0's if no providers are associated to this op.
			scheduleDate=scheduleDate.Date;//remove time component
			foreach(long opNum in listOpNums) {
				ApptSearchOperatorySchedule apptSearchOpSched=new ApptSearchOperatorySchedule();
				apptSearchOpSched.SchedDate=scheduleDate;
				apptSearchOpSched.ProviderNums=new List<long>();
				apptSearchOpSched.OperatoryNum=opNum;
				apptSearchOpSched.IsOpAvailable=new bool[288];
				for(int j=0;j<288;j++) {
					apptSearchOpSched.IsOpAvailable[j]=true;//Set entire operatory schedule to true. True=available.
				}
				listOpScheds.Add(apptSearchOpSched);
			}
			#region Fill OpScheds with Providers allowed to work in each operatory
			//Make explicit entries into dictProvNumsInOpsBySched if there are any SchedOps for each schedule OR add an entry to every operatory if none found.
			foreach(Schedule schedule in listSchedules.FindAll(x => x.SchedDate==scheduleDate)) {//use this loop to fill listProvsInOpBySched
				List<ScheduleOp> listSchedOpsForSchedule=listSchedOps.FindAll(x => x.ScheduleNum==schedule.ScheduleNum);
				if(listSchedOpsForSchedule.Count > 0) {
					AddProvNumToOps(dictProvNumsInOpsBySched,
							listSchedOpsForSchedule.Select(x => x.OperatoryNum).Distinct().ToList(),
							schedule.ProvNum);
				}
				else {//Provider scheduled to work, but not limited to specific operatory to add providerNum to all ops in opsProvPerSchedules
					AddProvNumToOps(dictProvNumsInOpsBySched,
						dictProvNumsInOpsBySched.Keys.ToList(),
						schedule.ProvNum);
				}
			}
			//Set each listOpScheds.ProviderNums to the corresponding providers via operatory OR schedules.
			SearchBehaviorCriteria searchBehaviorCriteria=(SearchBehaviorCriteria)PrefC.GetInt(PrefName.AppointmentSearchBehavior);
			foreach(Operatory op in listOps) {
				//If listBlockoutTypes has a non-zero entry, and 0 is only provNum in listProvNums, we are just looking for blockout schedules in ops.
				//Add zero to ProviderNums list for op if op has any blockout for the date we are searching. Unwanted blockouts are filtered out below.
				if(listBlockoutTypes.Exists(x => x>0) && listProvNums.Max()==0 && dictProvNumsInOpsBySched[op.OperatoryNum].Contains(0)) {
					listOpScheds.First(x => x.OperatoryNum==op.OperatoryNum).ProviderNums.Add(0);
				}
				//If the operatory does not have a primary and secondary provider, use all providers from the schedules.
				else if(dictProvNumsInOpsByOp[op.OperatoryNum][0]==0 && dictProvNumsInOpsByOp[op.OperatoryNum][1]==0) {
					if(searchBehaviorCriteria==SearchBehaviorCriteria.ProviderTimeOperatory && listSchedOps.Count==0) {
						//We are using ProviderTimeOp search logic and the providers are only assigned to their ops directly, NOT in their schedules.
						//In this case, an op with no primary or secondary provider means the op is unassigned, so we don't want to assign it.
						//This effectively excludes unassigned ops from ProviderTimeOp search logic for this specific case.
						continue;
					}
					listOpScheds.First(x => x.OperatoryNum==op.OperatoryNum).ProviderNums=dictProvNumsInOpsBySched[op.OperatoryNum];
				}
				else {//Otherwise; only add providers that intersect between schedules and being explicitly assigned to an operatory.
					List<long> listIntersectingProvNums=dictProvNumsInOpsBySched[op.OperatoryNum].Intersect(dictProvNumsInOpsByOp[op.OperatoryNum]).ToList();
					if(listIntersectingProvNums.Count() > 0) {
						listOpScheds.First(x => x.OperatoryNum==op.OperatoryNum).ProviderNums.AddRange(listIntersectingProvNums);
					}
				}
			}
			#endregion
			#region Remove provider availability for current appointments
			List<Appointment>listAppointmentsForDate=listAppointments.FindAll(x => x.Op!=0 && x.AptDateTime.Date==scheduleDate);
			foreach(Appointment appt in listAppointmentsForDate) {//Remove unavailable slots from schedule
				ApptSearchOperatorySchedule apptSearchOperatorySchedule=listOpScheds.FirstOrDefault(x => x.OperatoryNum==appt.Op);
				if(apptSearchOperatorySchedule==null) {
					continue;
				}
				int apptStartIndex=(int)appt.AptDateTime.TimeOfDay.TotalMinutes/5;
				for(int j=0;j<appt.Pattern.Length && apptStartIndex+j<apptSearchOperatorySchedule.IsOpAvailable.Length;j++) {//make unavailable all blocks of time during this appointment, until midnight
					apptSearchOperatorySchedule.IsOpAvailable[apptStartIndex+j]=false;//set time block to false, meaning something is scheduled here
				}
			}
			#endregion
			#region Remove provider availiabilty for blockouts set to Do Not Schedule
			List<long> listBlockoutsDoNotSchedule=new List<long>();
			List<Def> listBlockoutsAll=Defs.GetDefsForCategory(DefCat.BlockoutTypes,true);
			foreach(Def blockout in listBlockoutsAll) {
				if(blockout.ItemValue.Contains(BlockoutType.NoSchedule.GetDescription())) {
					listBlockoutsDoNotSchedule.Add(blockout.DefNum);//do not return results for blockouts set to 'Do Not Schedule'
					continue;
				}
				if(listBlockoutTypes.Exists(x => x>0) && !listBlockoutTypes.Contains(blockout.DefNum)) {
					listBlockoutsDoNotSchedule.Add(blockout.DefNum);//do not return results for blockout types that are not in listBlockoutTypes
				}
			}
			if(listBlockoutsDoNotSchedule.Count>0) {
				List<Schedule> listBlockouts=listSchedules.FindAll(x => x.ProvNum==0 && x.SchedType==ScheduleType.Blockout && x.SchedDate==scheduleDate 
					&& listBlockoutsDoNotSchedule.Contains(x.BlockoutType));
				foreach(Schedule blockout in listBlockouts) {
					//get length of blockout (how many 5 minute increments does it span)
					TimeSpan duration=blockout.StopTime.Subtract(blockout.StartTime);
					double fiveMinuteIncrements=Math.Ceiling(duration.TotalMinutes/5);
					int blockoutStartIndex=(int)blockout.StartTime.TotalMinutes/5;
					//Set each operatory as unavailable that has this blockout.
					List<ScheduleOp> listSchedOpsForBlockout=listSchedOps.FindAll(x => x.ScheduleNum==blockout.ScheduleNum);
					foreach(ScheduleOp schedOp in listSchedOpsForBlockout) {
						ApptSearchOperatorySchedule apptSearchOperatorySchedule=listOpScheds.FirstOrDefault(x => x.OperatoryNum==schedOp.OperatoryNum);
						if(apptSearchOperatorySchedule==null) {
							continue;
						}
						for(int i=0;i<fiveMinuteIncrements;i++) {
							apptSearchOperatorySchedule.IsOpAvailable[blockoutStartIndex+i]=false;
						}
					}
				}
			}
			#endregion
			//Return all ApptSearchOperatorySchedules for the providers passed in.
			return listOpScheds.FindAll(x => x.ProviderNums.Any(y => listProvNums.Contains(y)));
		}

		///<summary>Directly manipulates the dictionary passed in (key = OpNum, value = list of ProvNums) by adding the provNum to the dictionary's value
		///as needed.  Only adds the provNum for the OpNums passed in.</summary>
		private static void AddProvNumToOps(Dictionary<long,List<long>> dictProvNumsByOp,List<long> listOpNums,long provNum) {
			Meth.NoCheckMiddleTierRole();//no call to db, private method, manipulates the dictionary passed in.
			if(listOpNums==null || listOpNums.Count < 1) {
				return;
			}
			foreach(long opNum in listOpNums) {
				List<long> listProvNums;
				if(dictProvNumsByOp.TryGetValue(opNum,out listProvNums)) {
					if(listProvNums==null) {
						listProvNums=new List<long>();
					}
					if(listProvNums.Contains(provNum)) {
						continue;
					}
					listProvNums.Add(provNum);
				}
			}
		}

		///<summary>Returns a list of ApiAppointmentSlots. Can return an empty list. Does not consider blockouts.</summary>
		public static List<ApiAppointmentSlot> GetApiSlots(long provNum,DateTime dateStart,DateTime dateEnd,long lengthMinutes,long operatoryNum){
			//Some comments before we get started: (If the user does not provide an operatoryNum.)
			//We don't care which operatories current appointments are in.
			//We don't care which operatories the schedules are assigned to.
			//The only reason we consider ops at all is because our return value has to include an op, but any op for that provider will do.
			List<ApiAppointmentSlot> listApiAppointmentSlots=new List<ApiAppointmentSlot>();
			//1. Get all appointments for these providers for the date range.
			List<Appointment> listAppointments=Appointments.GetForProv(dateStart,dateEnd,provNum);
			//2. Get all schedules for the provider and date range: SchedType=1(prov), ProvNum, SchedDate.
			List<Schedule> listSchedules=Schedules.GetForProv(dateStart,dateEnd,provNum);
			//3. Get associated scheduleops. Each scheduleop is a 1:1 link between ScheduleNum and OperatoryNum.
			List<ScheduleOp> listScheduleOps=ScheduleOps.GetForSchedList(listSchedules);
			//4. User provided an operatoryNum. Remove what we don't want from the lists.
			if(operatoryNum!=0) {
				//Revised behavior: Consider provider's appointments in all operatories, instead of only the operatory the provider is assigned to.
				//Example: Two operatories; OpNum 1, and OpNum 2. Provider is only assigned to OpNum 2.
				//Provider has an appointment in OpNum 1 and an appointment in OpNum 2.
				//Return three available slots (between two operatories) instead of two.
				//Previous behavior: Only list appointments for the operatory that the user asked about.
				//listAppointments.RemoveAll(x => x.Op!=operatoryNum);
				//Only list scheduleOps for the operatory that the user asked about. (Still consider appointments in other operatories.)
				listScheduleOps.RemoveAll(x => x.OperatoryNum!=operatoryNum);
				//Only list the schedules for the operatory that the user asked about.
				listSchedules=listSchedules.Where(x => listScheduleOps.Any(y => y.ScheduleNum==x.ScheduleNum)).ToList();
				//5. The user provided an operatoryNum that the provider is not assigned to. Return an empty list.
				if(listScheduleOps.Count==0) {
					return listApiAppointmentSlots;
				}
			}
			int dayCount=(dateEnd-dateStart).Days;
			for(int i=0;i<dayCount;i++) {//Loop through each day.
				DateTime date=dateStart.AddDays(i);
				bool[] bool5=new bool[60*24/5];//Represents the entire 24 hr day in 5 minute blocks.
				//All blocks start out false.
				for(int j=0;j<listSchedules.Count;j++) { 
					//Mark certain blocks true.
					if(listSchedules[j].SchedDate!=date) {
						continue;
					}
					int indexStart=(int)listSchedules[j].StartTime.TotalMinutes/5;
					int indexEnd=(int)listSchedules[j].StopTime.TotalMinutes/5;
					for(int k=indexStart;k < indexEnd;k++) {
						bool5[k]=true;
					}
				}
				for(int j=0;j<listAppointments.Count;j++) {
					//Mark certain blocks false.
					if(listAppointments[j].AptDateTime.Date!=date) {
						continue;
					}
					int indexStart=(int)listAppointments[j].AptDateTime.TimeOfDay.TotalMinutes/5;
					int indexEnd=(int)listAppointments[j].EndTime.TimeOfDay.TotalMinutes/5;
					for(int k=indexStart;k < indexEnd;k++) {
						bool5[k]=false;
					}
				}
				int blockStart=-1;
				int blockEnd=0;
				for(int j=0;j < bool5.Length;j++) {
					if(bool5[j] && blockStart==-1) {//Beginning of true blocks.
						blockStart=j;
					}
					if(bool5[j]) {//Running endpoint of true blocks.
						blockEnd=j;
						continue;//Keep counting.
					}
					if(blockEnd==0) {//False blocks.
						continue;
					}
					//Final endpoint of true blocks.
					int appointmentLength=(blockEnd+1-blockStart)*5;//Includes the 5 minutes in the last block.
					//Eliminate any slots that are too short.
					//Add remaining slots to final result list.
					if(appointmentLength>=lengthMinutes) { 
						ApiAppointmentSlot apiAppointmentSlot=new ApiAppointmentSlot();
						apiAppointmentSlot.DateTimeStart=date.AddMinutes(blockStart*5);
						apiAppointmentSlot.DateTimeEnd=date.AddMinutes((blockEnd+1)*5);//Includes the 5 minutes in the last block.
						apiAppointmentSlot.ProvNum=provNum;
						listApiAppointmentSlots.Add(apiAppointmentSlot);
					}
					blockStart=-1;//Reset endpoint markers for searching remainder of array.
					blockEnd=0;
				}
				//Pick an op to assign to each slot.
				//First, look for an operatory in which this provider has an appointment scheduled.
				if(listApiAppointmentSlots.Exists(x => x.DateTimeStart.Date==date)) {//Slots were added today.
					//User provided an operatoryNum, use that.
					if(operatoryNum!=0) {
						listApiAppointmentSlots.Where(x => x.DateTimeStart.Date==date).ForEach(x => x.OpNum=operatoryNum);
					}
					else {
						Operatory operatory=Operatories.GetWhere(x => x.ProvDentist==provNum || x.ProvHygienist==provNum).FirstOrDefault();
						if(operatory is null && listScheduleOps.Count==0) {
							//Provider is not assigned to an operatory and not scheduled to an operatory, but is scheduled for the day.
							//OpNum is not included in the API request. No need to set operatoryNum, will default 0, just continue for this rare use case.
						}
						else if(operatory is null) { //If that fails, then look through list of scheduleops to see if one of the schedules for today is linked to an op.
							//If slots were added for this day, then it guarantees a non-empty list of schedules (and therefore ScheduleOps, too).
							operatoryNum=listScheduleOps.FindAll(x => listSchedules.Exists(y => y.ScheduleNum==x.ScheduleNum && y.SchedDate==date)).FirstOrDefault().OperatoryNum;
						}
						else {
							operatoryNum=operatory.OperatoryNum;
						}
						//Assign all slots for today the above operatoryNum.
						listApiAppointmentSlots.Where(x => x.DateTimeStart.Date==date).ForEach(x => x.OpNum=operatoryNum);
					}
				}
			}//Day
			return listApiAppointmentSlots;
		}



	}

	public class ApiAppointmentSlot{
		public DateTime DateTimeStart;
		public DateTime DateTimeEnd;
		public long ProvNum;
		public long OpNum;
	}

	///<summary>Holds information about an operatory's Schedule. Not actual database table.</summary>
	[Serializable]
	public class ApptSearchOperatorySchedule {
		///<summary>FK to Operatory</summary>
		public long OperatoryNum;
		///<summary>Date of the OperatorySchedule.</summary>
		public DateTime SchedDate;
		///<summary>This contains a bool for each 5 minute block throughout the day. True means operatory is open, False means operatory is in use.</summary>
		public bool[] IsOpAvailable;
		///<summary>List of providers 'allowed' to work in this operatory.</summary>
		public List<long> ProviderNums;

	}

	///<summary>The data that we need to get in order to run the appointment search</summary>
	[Serializable]
	public class ApptSearchData {
		///<summary></summary>
		public DateTime DateEvaluating;
		///<summary></summary>
		public Appointment AppointmentToAdd;
		///<summary></summary>
		public List<Schedule> ListSchedules=new List<Schedule>();
		///<summary></summary>
		public List<Appointment> ListAppointments=new List<Appointment>();
		///<summary></summary>
		public List<ScheduleOp> ListSchedOps=new List<ScheduleOp>();
		///<summary>Of the practice (ClinicNum 0) and, where clinics are used, of clinics.</summary>
		public List<Schedule> ListHolidays=new List<Schedule>();
	}

	/// <summary>The information about a single 5 min opening time slot. A single opening will typically have a provider unless it is a blockout.</summary>
	[Serializable]
	public class ScheduleOpening {
		/// <summary> The start time of the 5 min opening for this availability.</summary>
		public DateTime DateTimeAvail=DateTime.MinValue;
		/// <summary> The provider for this opening.  Can be 0 when this opening is representing a blockout.</summary>
		public long ProvNum=0;
		/// <summary> The clinic this opening was found in (this will be the clinic associated to the operatory).</summary>
		public long ClinicNum=0;
		/// <summary> The operatory this opening is for.  Can be 0 if this opening is a dynamic prov schedule.</summary>
		public long OpNum=0;
		///<summary>FK to definition.DefNum (DefCat.BlockoutTypes): the blockout type this opening was found in, when the search was for blockout types
		///(ApptSearch.GetSearchResultsForBlockouts). 0 otherwise.</summary>
		public long BlockoutDefNum=0;
	}
	
}
