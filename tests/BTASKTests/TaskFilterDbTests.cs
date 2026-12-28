// Integration tests for the Task Filter against the scratch database of TaskFilterDb: the lists the Task Filter window hands to the task
// queries, with the "Unassigned" clinic and region choices and with one specific patient. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BTASKTests {
	[TestClass]
	public class TaskFilterDbTests {
		private static readonly long U=TaskFilters.UnassignedNum;

		[TestInitialize]
		public void TestInitialize() {
			TaskFilterDb.Begin();
		}

		///<summary>The TaskNums a task list shows with these filters, the way UserControlTasks asks for them (Tasks.RefreshChildren).</summary>
		private static List<long> GetShown(List<long> listClinicNums,List<long> listRegionNums,Patient patient=null,Userod userod=null) {
			userod=userod??TaskFilterDb.UserAll;
			return Tasks.RefreshChildren(TaskFilterDb.TaskListMain.TaskListNum,false,DateTime.MinValue,userod.UserNum,0,TaskType.All,false,
				listClinicNums,listRegionNums,DateTime.MinValue,DateTime.MinValue,patient)
				.Select(x => x.TaskNum).ToList();
		}

		private static List<long> L(params long[] arrayNums) {
			return arrayNums.ToList();
		}

		private static void AssertShown(List<long> listExpected,List<long> listActual,string message) {
			CollectionAssert.AreEquivalent(listExpected,listActual,message+" Expected "+string.Join(",",listExpected)+"; got "+string.Join(",",listActual)+".");
		}

		///<summary>The tasks whose patient or appointment has no clinic, plus the task with nothing attached.</summary>
		private static List<long> GetNoClinicTasks() {
			return L(TaskFilterDb.TaskPat0,TaskFilterDb.TaskAptPatANoClinic,TaskFilterDb.TaskNone);
		}

		[TestMethod]
		public void AllAndDefault_ShowEveryTask_AsBefore() {
			List<long> listAll=L(TaskFilterDb.TaskPatA,TaskFilterDb.TaskPatB,TaskFilterDb.TaskPatC,TaskFilterDb.TaskPat0,TaskFilterDb.TaskAptPatANoClinic,
				TaskFilterDb.TaskAptPat0ClinicB,TaskFilterDb.TaskNone);
			AssertShown(listAll,GetShown(L(),L()),"All clinics and all regions.");
			AssertShown(listAll,GetShown(L(0),L(0)),"The Headquarters default ({0} and {0}) for a user who may see every clinic.");
		}

		///<summary>All clinics are those that the user may see; the tasks of no clinic, and those with nothing attached, are shown to everybody (owner, 2026-12-27).</summary>
		[TestMethod]
		public void AllAndDefault_ForAUserLimitedToClinics_AreTheirsAndThoseOfNoClinic() {
			List<long> listOwn=GetNoClinicTasks().Concat(L(TaskFilterDb.TaskPatA)).ToList();
			AssertShown(listOwn,GetShown(L(),L(),userod:TaskFilterDb.UserClinicA),"All clinics.");
			AssertShown(listOwn,GetShown(L(TaskFilterDb.ClinicB.ClinicNum),L(),userod:TaskFilterDb.UserClinicA),"A clinic that is not theirs.");
			Userod userodNoClinic=UserodT.CreateUser(isClinicIsRestricted:true);
			AssertShown(GetNoClinicTasks(),GetShown(L(0),L(0),userod:userodNoClinic),"A limited user without any clinic.");
		}

		///<summary>Whatever filter the list or the practice has, a user who is limited to clinics gets the tasks of these and of no clinic: in the list, in Search, in the figures and in Tasks of
		///an appointment, also with the filters disabled. Everybody else, and everybody with clinics off, gets every task.</summary>
		[TestMethod]
		public void ForAUserLimitedToClinics_SearchAndFiguresAreAsTheList_WhateverItsFilter() {
			long taskListNum=TaskFilterDb.TaskListMain.TaskListNum;
			Appointment appointmentB=Appointments.GetOneApt(Tasks.GetOne(TaskFilterDb.TaskAptPat0ClinicB).KeyNum);
			string Read(params long[] arrayFilter) {//what UserControlTasks.SetFiltersToDefault sets: 0 without a filter, nothing with the filters disabled
				return "list "+GetShown(L(arrayFilter),L(arrayFilter),userod:Security.CurUser).Count+", new "
					+TaskLists.RefreshMainTrunk(Security.CurUser.UserNum,TaskType.All).Single(x => x.TaskListNum==taskListNum).NewTaskCount+", search "+SearchSynthetic().Count+", appointment "+Tasks.GetMany(appointmentB.AptNum).Count
					+", patient "+Tasks.GetCountPatientTickets(TaskFilterDb.PatB.PatNum);
			}
			void SetFilters(EnumTaskFilterType filterOfList,EnumTaskFilterType filterDefault) {
				DataCore.NonQ("UPDATE tasklist SET GlobalTaskFilterType="+(int)filterOfList+" WHERE TaskListNum="+taskListNum);
				Prefs.UpdateInt(PrefName.TasksGlobalFilterType,(int)filterDefault);
				Cache.Refresh(InvalidType.Prefs);
			}
			Userod userodWas=Security.CurUser;
			Security.CurUser=TaskFilterDb.UserClinicA;
			Prefs.UpdateBool(PrefName.TasksNewTrackedByUser,false);//the numbers beside the lists: every new task
			try {
				Assert.AreEqual("list 4, new 4, search 4, appointment 0, patient 0",Read(0),"By the practice's default, clinic.");
				SetFilters(EnumTaskFilterType.None,EnumTaskFilterType.Clinic);
				Assert.AreEqual("list 4, new 4, search 4, appointment 0, patient 0",Read(0),"The list has no filter.");
				SetFilters(EnumTaskFilterType.Default,EnumTaskFilterType.None);
				Assert.AreEqual("list 4, new 4, search 4, appointment 0, patient 0",Read(0),"The practice's default is no filter.");
				SetFilters(EnumTaskFilterType.Clinic,EnumTaskFilterType.None);
				Assert.AreEqual("list 4, new 4, search 4, appointment 0, patient 0",Read(0),"The list has a filter of its own.");
				SetFilters(EnumTaskFilterType.Default,EnumTaskFilterType.Disabled);
				Assert.AreEqual("list 4, new 4, search 4, appointment 0, patient 0",Read(),"The filters are disabled.");
				Security.CurUser=TaskFilterDb.UserAll;
				Assert.AreEqual("list 7, new 7, search 7, appointment 1, patient 1",Read(),"The filters are disabled, for a user who isn't limited.");
				Security.CurUser=TaskFilterDb.UserClinicA;
				Prefs.UpdateBool(PrefName.EasyNoClinics,true);
				Assert.AreEqual("list 7, new 7, search 7, appointment 1, patient 1",Read(),"The practice has no clinics.");
			}
			finally {
				Security.CurUser=userodWas;
				Prefs.UpdateBool(PrefName.EasyNoClinics,false);
				SetFilters(EnumTaskFilterType.Default,EnumTaskFilterType.Clinic);
			}
		}

		///<summary>The tasks of the synthetic set that Search finds for the user who is logged on.</summary>
		private static List<long> SearchSynthetic() {
			List<long> listAll=L(TaskFilterDb.TaskPatA,TaskFilterDb.TaskPatB,TaskFilterDb.TaskPatC,TaskFilterDb.TaskPat0,TaskFilterDb.TaskAptPatANoClinic,TaskFilterDb.TaskAptPat0ClinicB,
				TaskFilterDb.TaskNone);
			return Tasks.GetTasksNumsForSearch(0,new List<long>(),new List<long>(),DateTime.MinValue,DateTime.MinValue,DateTime.MinValue,DateTime.MinValue,"Synthetic","",0,0,false,true,false,false)
				.Intersect(listAll).ToList();
		}

		///<summary>Search, the figures beside the tabs and Tasks of an appointment follow the lists.</summary>
		[TestMethod]
		public void SearchFiguresAndTasksOfAnAppointment_FollowTheUsersClinics() {
			List<long> listAll=L(TaskFilterDb.TaskPatA,TaskFilterDb.TaskPatB,TaskFilterDb.TaskPatC,TaskFilterDb.TaskPat0,TaskFilterDb.TaskAptPatANoClinic,TaskFilterDb.TaskAptPat0ClinicB,
				TaskFilterDb.TaskNone);
			Task taskAptB=Tasks.GetOne(TaskFilterDb.TaskAptPat0ClinicB);
			Task taskAptNone=Tasks.GetOne(TaskFilterDb.TaskAptPatANoClinic);
			Userod userodWas=Security.CurUser;
			try {
				Security.CurUser=TaskFilterDb.UserAll;
				AssertShown(listAll,SearchSynthetic(),"Search, not limited.");
				Assert.AreEqual("1 1 1 1",Tasks.GetMany(taskAptB.KeyNum).Count+" "+Tasks.GetMany(taskAptNone.KeyNum).Count+" "+Tasks.GetCountPatientTickets(TaskFilterDb.PatB.PatNum)+" "
					+Tasks.GetCountPatientTickets(TaskFilterDb.PatA.PatNum));
				Security.CurUser=TaskFilterDb.UserClinicA;
				AssertShown(GetNoClinicTasks().Concat(L(TaskFilterDb.TaskPatA)).ToList(),SearchSynthetic(),"Search, limited to clinic A.");
				Assert.AreEqual("0 1 0 1",Tasks.GetMany(taskAptB.KeyNum).Count+" "+Tasks.GetMany(taskAptNone.KeyNum).Count+" "+Tasks.GetCountPatientTickets(TaskFilterDb.PatB.PatNum)+" "
					+Tasks.GetCountPatientTickets(TaskFilterDb.PatA.PatNum));
			}
			finally {
				Security.CurUser=userodWas;
			}
			//"Open Tasks (n)": the open tasks that the user wrote.
			long userNum=TaskFilterDb.UserClinicA.UserNum;
			int countWas=Tasks.GetCountOpenTickets(userNum);
			TaskList taskList=TaskListT.CreateTaskList("Synthetic open tasks");
			foreach(Patient patient in new[] { TaskFilterDb.PatA,TaskFilterDb.PatB,TaskFilterDb.Pat0 }) {
				TaskT.CreateTask(taskListNum:taskList.TaskListNum,keyNum:patient.PatNum,descript:"Written by the user",objectType:TaskObjectType.Patient,userNum:userNum);
			}
			int countNew=Tasks.GetCountOpenTickets(userNum)-countWas;
			DataCore.NonQ("DELETE FROM task WHERE TaskListNum="+taskList.TaskListNum);//the other tests count the tasks of these patients
			Assert.AreEqual(2,countNew);
		}

		[TestMethod]
		public void ClinicUnassigned_ShowsTasksWithNoClinic() {
			AssertShown(GetNoClinicTasks(),GetShown(L(U),L()),"Clinic: Unassigned.");
		}

		[TestMethod]
		public void ClinicUnassigned_UsesTheAppointmentsClinic_ForAppointmentTasks() {
			List<long> listShown=GetShown(L(U),L());
			Assert.IsTrue(listShown.Contains(TaskFilterDb.TaskAptPatANoClinic),"Patient A has clinic A, but the appointment has none.");
			Assert.IsFalse(listShown.Contains(TaskFilterDb.TaskAptPat0ClinicB),"The patient has no clinic, but the appointment is in clinic B.");
		}

		[TestMethod]
		public void ClinicUnassigned_TogetherWithARealClinic() {
			AssertShown(GetNoClinicTasks().Concat(L(TaskFilterDb.TaskPatA)).ToList(),GetShown(L(U,TaskFilterDb.ClinicA.ClinicNum),L()),
				"Clinic: Unassigned and A.");
			AssertShown(GetNoClinicTasks().Concat(L(TaskFilterDb.TaskPatB,TaskFilterDb.TaskAptPat0ClinicB)).ToList(),
				GetShown(L(TaskFilterDb.ClinicB.ClinicNum,U),L(0)),"Clinic: B and Unassigned, with the region list at its default.");
		}

		[TestMethod]
		public void RealClinic_StillShowsTasksWithNoClinic_As24_3Did() {
			//INFERRED (docs/port-notes/B-TASK.md): tasks with clinic 0 stay visible under every clinic filter, as in 24.3.
			AssertShown(GetNoClinicTasks().Concat(L(TaskFilterDb.TaskPatA)).ToList(),GetShown(L(TaskFilterDb.ClinicA.ClinicNum),L()),"Clinic: A.");
		}

		[TestMethod]
		public void RegionUnassigned_ShowsTasksOfClinicsWithNoRegion() {
			AssertShown(GetNoClinicTasks().Concat(L(TaskFilterDb.TaskPatC)).ToList(),GetShown(L(),L(U)),"Region: Unassigned.");
			AssertShown(GetNoClinicTasks().Concat(L(TaskFilterDb.TaskPatC)).ToList(),GetShown(L(0),L(U)),
				"Region: Unassigned, with the clinic list at its default.");
		}

		[TestMethod]
		public void RegionUnassigned_TogetherWithARealRegion() {
			AssertShown(GetNoClinicTasks().Concat(L(TaskFilterDb.TaskPatC,TaskFilterDb.TaskPatA)).ToList(),
				GetShown(L(),L(U,TaskFilterDb.Region1.DefNum)),"Region: Unassigned and region 1.");
			AssertShown(GetNoClinicTasks().Concat(L(TaskFilterDb.TaskPatB,TaskFilterDb.TaskAptPat0ClinicB)).ToList(),
				GetShown(L(),L(TaskFilterDb.Region2.DefNum)),"Region: region 2 alone is unchanged.");
		}

		[TestMethod]
		public void RegionUnassigned_RespectsClinicRestrictions() {
			//The user may only see clinic A. Clinic C has no region but is not the user's, so its task stays hidden.
			AssertShown(GetNoClinicTasks(),GetShown(L(),L(U),userod:TaskFilterDb.UserClinicA),"Region: Unassigned for a user restricted to A.");
			AssertShown(GetNoClinicTasks(),GetShown(L(U),L(),userod:TaskFilterDb.UserClinicA),"Clinic: Unassigned for a user restricted to A.");
		}

		[TestMethod]
		public void UnassignedKey_WorksInEveryTaskQuery() {
			//The open-tickets query of the Patient Tickets tab joins differently; the filter must hold there as well.
			long userNum=TaskFilterDb.UserAll.UserNum;
			CollectionAssert.AreEqual(L(TaskFilterDb.TaskPat0),
				Tasks.RefreshPatientTickets(TaskFilterDb.Pat0.PatNum,userNum,L(U),L()).Select(x => x.TaskNum).ToList());
			Assert.AreEqual(0,Tasks.RefreshPatientTickets(TaskFilterDb.PatA.PatNum,userNum,L(U),L()).Count,"Patient A has clinic A.");
			Assert.AreEqual(0,Tasks.RefreshPatientTickets(TaskFilterDb.PatC.PatNum,userNum,L(U),L()).Count,"Clinic C is a clinic.");
			CollectionAssert.AreEqual(L(TaskFilterDb.TaskPatC),
				Tasks.RefreshPatientTickets(TaskFilterDb.PatC.PatNum,userNum,L(),L(U)).Select(x => x.TaskNum).ToList(),"Clinic C has no region.");
		}

		///<summary>READS-TASKS, TB3: the tab for the patient's tasks showed a dash in place of the name.</summary>
		[TestMethod]
		public void PatientTickets_HaveThePatientsName() {
			foreach(List<long> listClinicNums in new[] { null,L(U) }) {
				Task task=Tasks.RefreshPatientTickets(TaskFilterDb.Pat0.PatNum,TaskFilterDb.UserAll.UserNum,listClinicNums,listClinicNums==null ? null : L()).Single(x => x.TaskNum==TaskFilterDb.TaskPat0);
				StringAssert.StartsWith(task.PatientName,TaskFilterDb.Pat0.LName+", ");
				StringAssert.StartsWith(TaskAboutText.GetBefore(task,task.PatientName,null,""),task.PatientName+" - ");
			}
		}

		[TestMethod]
		public void SpecificPatient_ShowsTasksOfThePatientAndOfItsAppointments() {
			AssertShown(L(TaskFilterDb.TaskPatA,TaskFilterDb.TaskAptPatANoClinic),GetShown(L(),L(),TaskFilterDb.PatA),"Patient A, all clinics.");
			AssertShown(L(TaskFilterDb.TaskPat0,TaskFilterDb.TaskAptPat0ClinicB),GetShown(L(),L(),TaskFilterDb.Pat0),"The patient with no clinic.");
			AssertShown(L(TaskFilterDb.TaskPatB),GetShown(L(),L(),TaskFilterDb.PatB),"Patient B.");
		}

		[TestMethod]
		public void SpecificPatient_CombinesWithUnassigned() {
			AssertShown(L(TaskFilterDb.TaskAptPatANoClinic),GetShown(L(U),L(),TaskFilterDb.PatA),"Patient A and Clinic: Unassigned.");
			AssertShown(L(TaskFilterDb.TaskPat0,TaskFilterDb.TaskAptPat0ClinicB),GetShown(L(TaskFilterDb.ClinicB.ClinicNum),L(),TaskFilterDb.Pat0),
				"The patient with no clinic and Clinic: B.");
			AssertShown(L(TaskFilterDb.TaskPatC),GetShown(L(),L(U),TaskFilterDb.PatC),"Patient C and Region: Unassigned.");
		}

		[TestMethod]
		public void FilterText_NamesUnassigned() {
			Assert.AreEqual("Unassigned,Synthetic A",string.Join(",",L(U,TaskFilterDb.ClinicA.ClinicNum).Select(x => TaskFilters.GetClinicFilterText(x))));
			Assert.AreEqual("Unassigned,Synthetic Region 2",
				string.Join(",",L(U,TaskFilterDb.Region2.DefNum).Select(x => TaskFilters.GetRegionFilterText(x))));
		}
	}
}
