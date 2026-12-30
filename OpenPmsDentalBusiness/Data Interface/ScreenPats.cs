using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDentalBusiness {
	///<summary></summary>
	public class ScreenPats {
		///<summary></summary>
		public static long Insert(ScreenPat screenPat) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				screenPat.ScreenPatNum=Meth.GetLong(MethodBase.GetCurrentMethod(),screenPat);
				return screenPat.ScreenPatNum;
			}
			if(ImagesCalls.IsOn()) {//MA-ROUTE-FORMS
				ScreenSaves.AddPatient(screenPat);
				return screenPat.ScreenPatNum;
			}
			return Crud.ScreenPatCrud.Insert(screenPat);
		}

		/// <summary></summary>
		public static List<ScreenPat> GetForScreenGroup(long screenGroupNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ScreenPat>>(MethodBase.GetCurrentMethod(),screenGroupNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Images)) {//READS-SCHOOL
				return Api.ImagesArea.ScreenReads.GetPatients(screenGroupNum);
			}
			string command="SELECT * FROM screenpat WHERE ScreenGroupNum ="+POut.Long(screenGroupNum)+" ORDER BY ScreenPatNum";//without it a new patient takes the place of a deleted one
			return Crud.ScreenPatCrud.SelectMany(command);
		}

		///<summary>Inserts, updates, or deletes rows to reflect changes between listScreenPats and stale listScreenPatsOld.</summary>
		public static bool Sync(List<ScreenPat> listScreenPats,List<ScreenPat> listScreenPatsOld) {
			ImagesCalls.CheckDirect("ScreenPats.Sync");//MA-ROUTE-FORMS
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),listScreenPats,listScreenPatsOld);
			}
			return Crud.ScreenPatCrud.Sync(listScreenPats,listScreenPatsOld);
		}

		/*
		Only pull out the methods below as you need them.  Otherwise, leave them commented out.

		///<summary></summary>
		public static List<ScreenPat> Refresh(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ScreenPat>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM screenpat WHERE PatNum = "+POut.Long(patNum);
			return Crud.ScreenPatCrud.SelectMany(command);
		}

		///<summary>Gets one ScreenPat from the db.</summary>
		public static ScreenPat GetOne(long screenPatNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<ScreenPat>(MethodBase.GetCurrentMethod(),screenPatNum);
			}
			return Crud.ScreenPatCrud.SelectOne(screenPatNum);
		}


		///<summary></summary>
		public static void Update(ScreenPat screenPat){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),screenPat);
				return;
			}
			Crud.ScreenPatCrud.Update(screenPat);
		}

		///<summary></summary>
		public static void Delete(long screenPatNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),screenPatNum);
				return;
			}
			string command= "DELETE FROM screenpat WHERE ScreenPatNum = "+POut.Long(screenPatNum);
			Db.NonQ(command);
		}
		*/
	}
}