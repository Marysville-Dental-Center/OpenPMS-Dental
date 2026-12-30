using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDentalBusiness{
  ///<summary></summary>
	public class ScreenGroups{
		///<summary></summary>
		public static List<ScreenGroup> Refresh(DateTime dateFrom,DateTime dateTo){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ScreenGroup>>(MethodBase.GetCurrentMethod(),dateFrom,dateTo);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Images)) {//READS-SCHOOL
				return Api.ImagesArea.ScreenReads.GetGroups(dateFrom,dateTo);
			}
			string command =
				"SELECT * from screengroup "
				+"WHERE SGDate >= "+POut.DateT(dateFrom)+" "
				+"AND SGDate < "+POut.DateT(dateTo.AddDays(1))+" "//Was including entries form the next day. Changed from <= to <.
				//added one day since it's calculated based on midnight.
				+"ORDER BY SGDate,ScreenGroupNum";
			return Crud.ScreenGroupCrud.SelectMany(command);
		}

		public static ScreenGroup GetScreenGroup(long screenGroupNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<ScreenGroup>(MethodBase.GetCurrentMethod(),screenGroupNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Images)) {//READS-SCHOOL
				return Api.Rows.ApiRows.Get<ScreenGroup>(screenGroupNum);
			}
			string command=
				"SELECT * FROM screengroup WHERE ScreenGroupNum="+POut.Long(screenGroupNum);
			return Crud.ScreenGroupCrud.SelectOne(command);
		}

		///<summary>What Edit Screening Group shows: the patients expected and the screenings, with the patients' names and whose sheet each screening has.</summary>
		public static ScreenGroupWindowData GetForWindow(long screenGroupNum) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Images)) {//READS-SCHOOL
				return ScreenReads.GetWindow(screenGroupNum);
			}
			ScreenGroupWindowData screenGroupWindowData=new ScreenGroupWindowData { ListScreenPats=ScreenPats.GetForScreenGroup(screenGroupNum),ListScreens=Screens.GetScreensForGroup(screenGroupNum) };
			List<long> listPatNums=screenGroupWindowData.ListScreenPats.Select(x => x.PatNum).Distinct().ToList();
			Patients.GetLimForPats(listPatNums).ForEach(x => screenGroupWindowData.DictNames[x.PatNum]=x.GetNameLF());
			List<Sheet> listSheets=Sheets.GetSheets(screenGroupWindowData.ListScreens.Select(x => x.SheetNum).Distinct().ToList());
			foreach(Screen screen in screenGroupWindowData.ListScreens) {
				Sheet sheet=listSheets.Find(x => x.SheetNum==screen.SheetNum);
				if(sheet!=null) {
					screenGroupWindowData.DictSheetPatNums[screen.ScreenNum]=sheet.PatNum;
				}
			}
			return screenGroupWindowData;
		}

		///<summary></summary>
		public static long Insert(ScreenGroup screenGroup) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				screenGroup.ScreenGroupNum=Meth.GetLong(MethodBase.GetCurrentMethod(),screenGroup);
				return screenGroup.ScreenGroupNum;
			}
			if(ImagesCalls.IsOn()) {//MA-ROUTE-FORMS
				screenGroup.ScreenGroupNum=0;//it can be a copy of the last one
				ScreenSaves.SaveGroup(screenGroup,null,new List<ScreenPat>(),new List<ScreenPat>());
				return screenGroup.ScreenGroupNum;
			}
			return Crud.ScreenGroupCrud.Insert(screenGroup);
		}

		///<summary>Saves what changed since screenGroupOld (PutChanges). False: another computer deleted the group, and nothing is saved.</summary>
		public static bool Update(ScreenGroup screenGroup,ScreenGroup screenGroupOld) {
			ImagesCalls.CheckDirect("ScreenGroups.Update");//MA-ROUTE-FORMS: with its patients (ScreenSaves.SaveGroup)
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),screenGroup,screenGroupOld);
			}
			ScreenGroup screenGroupStored=GetScreenGroup(screenGroup.ScreenGroupNum);
			if(screenGroupStored==null) {
				return false;
			}
			Crud.ScreenGroupCrud.Update(PutChanges(screenGroupStored,screenGroup,screenGroupOld),screenGroupStored);
			return true;
		}

		///<summary>The stored group with what a window changed since screenGroupOld, the group as the window showed it: what another computer changed meanwhile stays. Of a field that both
		///changed, the last save counts. The provider and his name are one value: a name that is typed is nobody's.</summary>
		public static ScreenGroup PutChanges(ScreenGroup screenGroupStored,ScreenGroup screenGroup,ScreenGroup screenGroupOld) {
			ScreenGroup screenGroupNew=screenGroupStored.Copy();
			if(screenGroup.Description!=screenGroupOld.Description) {
				screenGroupNew.Description=screenGroup.Description;
			}
			if(screenGroup.SGDate.Date!=screenGroupOld.SGDate.Date) {
				screenGroupNew.SGDate=screenGroup.SGDate;
			}
			if(screenGroup.ProvNum!=screenGroupOld.ProvNum || screenGroup.ProvName!=screenGroupOld.ProvName) {
				screenGroupNew.ProvNum=screenGroup.ProvNum;
				screenGroupNew.ProvName=screenGroup.ProvName;
			}
			if(screenGroup.PlaceService!=screenGroupOld.PlaceService) {
				screenGroupNew.PlaceService=screenGroup.PlaceService;
			}
			if(screenGroup.County!=screenGroupOld.County) {
				screenGroupNew.County=screenGroup.County;
			}
			if(screenGroup.GradeSchool!=screenGroupOld.GradeSchool) {
				screenGroupNew.GradeSchool=screenGroup.GradeSchool;
			}
			if(screenGroup.SheetDefNum!=screenGroupOld.SheetDefNum) {
				screenGroupNew.SheetDefNum=screenGroup.SheetDefNum;
			}
			return screenGroupNew;
		}

		///<summary>This will also delete all screen items, so may need to ask user first.</summary>
		public static void Delete(ScreenGroup screenGroup){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),screenGroup);
				return;
			}
			if(ImagesCalls.IsOn()) {//MA-ROUTE-FORMS
				ScreenSaves.DeleteGroup(screenGroup.ScreenGroupNum);
				return;
			}
			string command="SELECT SheetNum FROM screen WHERE ScreenGroupNum="+POut.Long(screenGroup.ScreenGroupNum)+" AND SheetNum!=0";
			DataTable table=Db.GetTable(command);
			for(int i=0;i<table.Rows.Count;i++) {//Delete any attached sheets if the screen gets deleted.
				Sheets.Delete(PIn.Long(table.Rows[i]["SheetNum"].ToString()));
			}
			command="DELETE FROM screen WHERE ScreenGroupNum ='"+POut.Long(screenGroup.ScreenGroupNum)+"'";
			Db.NonQ(command);
			command="DELETE FROM screengroup WHERE ScreenGroupNum ='"+POut.Long(screenGroup.ScreenGroupNum)+"'";
			Db.NonQ(command);
		}
	}

}













