using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Diagnostics;
using System.Reflection;
using OpenPmsDentalBusiness.Api.AccountingArea;

namespace OpenPmsDentalBusiness{
	///<summary>The two lists get refreshed the first time they are needed rather than at startup.</summary>
	public class Reconciles {
		///<summary></summary>
		public static List<Reconcile> GetList(long accountNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Reconcile>>(MethodBase.GetCurrentMethod(),accountNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Accounting)) {//RD-7
				return AccountingReads.GetReconciles(accountNum);
			}
			string command="SELECT * FROM reconcile WHERE AccountNum="+POut.Long(accountNum)
				+" ORDER BY DateReconcile,ReconcileNum";
			return Crud.ReconcileCrud.SelectMany(command);
		}

		///<summary>Gets one reconcile as it is stored now. Null when it is gone.</summary>
		public static Reconcile GetOne(long reconcileNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Reconcile>(MethodBase.GetCurrentMethod(),reconcileNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Accounting)) {//RD-7
				return AccountingReads.GetReconcile(reconcileNum);
			}
			string command="SELECT * FROM reconcile WHERE ReconcileNum="+POut.Long(reconcileNum);
			return Crud.ReconcileCrud.SelectOne(command);
		}

		///<summary></summary>
		public static long Insert(Reconcile reconcile) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				reconcile.ReconcileNum=Meth.GetLong(MethodBase.GetCurrentMethod(),reconcile);
				return reconcile.ReconcileNum;
			}
			AccountingCalls.CheckDirect("Reconciles.Insert");//routed, AccountingSaves.SaveReconcile
			return Crud.ReconcileCrud.Insert(reconcile);
		}

		///<summary></summary>
		public static void Update(Reconcile reconcile) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),reconcile);
				return;
			}
			AccountingCalls.CheckDirect("Reconciles.Update");//the same
			Crud.ReconcileCrud.Update(reconcile);
		}

		///<summary>After Save: who locked it or took the lock off is in the Audit Trail (owner, 2026-12-24). reconcileStored: as it was stored before, null for none. isReopened: the lock was
		///taken off, something changed, and it was locked again before Save. Through the OpenPMS API the API writes the lines.</summary>
		public static void LogLock(Reconcile reconcileStored,Reconcile reconcile,bool isReopened) {
			Meth.NoCheckMiddleTierRole();
			if(reconcileStored==null) {
				return;
			}
			string text="Reconcile #"+reconcile.ReconcileNum+" of "+reconcile.DateReconcile.ToShortDateString()+", account "+Accounts.GetDescript(reconcile.AccountNum)+": ";
			if(reconcileStored.IsLocked && (!reconcile.IsLocked || isReopened)) {
				SecurityLogs.MakeLogEntry(EnumPermType.AccountingEdit,0,text+"unlocked.");
			}
			if(reconcile.IsLocked && (!reconcileStored.IsLocked || isReopened)) {
				SecurityLogs.MakeLogEntry(EnumPermType.AccountingEdit,0,text+"locked.");
			}
		}

		///<summary>Throws exception if Reconcile is in use.</summary>
		public static void Delete(Reconcile reconcile) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),reconcile);
				return;
			}
			AccountingCalls.CheckDirect("Reconciles.Delete");//routed, AccountingSaves.DeleteReconcile
			//check to see if any journal entries are attached to this Reconcile
			string command="SELECT COUNT(*) FROM journalentry WHERE ReconcileNum="+POut.Long(reconcile.ReconcileNum);
			if(Db.GetCount(command)!="0"){
				throw new ApplicationException(Lans.g("FormReconcileEdit",
					"Not allowed to delete a Reconcile with existing journal entries."));
			}
			command="DELETE FROM reconcile WHERE ReconcileNum = "+POut.Long(reconcile.ReconcileNum);
			Db.NonQ(command);
		}
	}

}




