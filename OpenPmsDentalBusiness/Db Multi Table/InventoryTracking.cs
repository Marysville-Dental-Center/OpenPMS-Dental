// Inventory tracking (docs/specs/inventory-tracking.md): what completing, un-completing and deleting procedures, confirming materials, receiving,
// counting, adjusting, dispensing and the repair do to stock. The low-stock and expiring alerts are the OpenPMS API's since OS-ALERTS
// (docs/specs/od-service-jobs-api.md, section 3): its InventoryAlerts check reads these tables.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using CodeBase;
using OpenPmsDentalBusiness.Api.SuppliesArea;

namespace OpenPmsDentalBusiness {
	///<summary>Inventory tracking. Every stock change is written through SupplyLedgers.InsertMany (ledger first, then the counters from the ledger).
	///Completing a procedure never deducts by itself: it records the procedure as awaiting materials, and only ConfirmMaterials (the Materials used
	///panel, the Awaiting Materials list) deducts what a user confirmed.</summary>
	public class InventoryTracking {
		public const string REASON_UNCOMPLETED="Procedure no longer complete";
		public const string REASON_DELETED="Procedure deleted";
		public const string REASON_CORRECTED="Materials corrected";
		public const string REASON_ON_HAND_EDITED="On hand edited";
		public const string REASON_OPENING="Opening balance";
		public const string REASON_DISPENSED="Dispensed";
		public const string REASON_MOVED_TO_LOT="Lot number entered: moved from stock without a lot";
		public const string REASON_REPAIRED="Repair: procedure no longer complete";

		///<summary>Raised in the program, on the thread that completed it, for each procedure that became complete (Procedures.Insert of a complete
		///procedure, Procedures.Update to complete) while inventory tracking is on, also when the work ran on the Middle Tier. The main window
		///collects them from its own thread only and opens one Materials used panel per user action. Never raised on the Middle Tier server's side
		///for a client.</summary>
		public static event Action<long> ProcSetComplete;
		///<summary>CH-AUTO-3: raised like ProcSetComplete, in the program on the thread that completed it, for each procedure that became complete,
		///whether inventory tracking is on or off. The main window's after-completion steps (MaterialsUsedL: the Materials used panel while tracking
		///is on, then the attachment prompt) collect it.</summary>
		public static event Action<long> ProcCompleted;

		#region Settings
		///<summary>Databases (server and name) known to have the inventory tables. Only a positive answer is remembered: a database gets the tables
		///from the fork migration while the program runs, never loses them.</summary>
		private static readonly HashSet<string> _hashSetDatabasesInstalled=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		private static readonly object _lockInstalled=new object();

		///<summary>True when the connected database has the inventory tables (the fork migration ran on it). Every hook that reads or writes them
		///checks this first, so a database without them (a scratch database built from the Open Dental reference) is never asked for them.</summary>
		public static bool IsInstalled() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod());
			}
			if(SupplyReads.IsOn()) {//RD-7: the OpenPMS API's database has them
				return true;
			}
			string key=DataConnectionBase.DataConnection.GetServerName()+"/"+DataConnectionBase.DataConnection.GetDatabaseName();
			lock(_lockInstalled) {
				if(_hashSetDatabasesInstalled.Contains(key)) {
					return true;
				}
			}
			bool isInstalled=PIn.Long(Db.GetCount("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() "
				+"AND TABLE_NAME='supplyledger'"))>0;
			if(isInstalled) {
				lock(_lockInstalled) {
					_hashSetDatabasesInstalled.Add(key);
				}
			}
			return isInstalled;
		}

		///<summary>The program's setting that turns inventory tracking on (boolean, "0" or "1"; forksetting, FORKSET-2 moved it from the preference
		///row ForkInventoryTrackingEnabled): read through the cache, written by SaveSettings. No database has the row until the office saves the
		///settings, and without it tracking is off. While off the Materials used panel never opens, completing a procedure records nothing and nothing
		///is deducted; receipts, counts and manual adjustments still go through the stock ledger.</summary>
		public const string KEY_ENABLED="InventoryTrackingEnabled";
		///<summary>The program's setting with the lead days of the Inventory Expiring alert (integer, 30 when the row is missing; 0 turns the alert
		///off). FORKSET-2 moved it from the preference row ForkInventoryExpiryAlertDays. The OpenPMS API's InventoryAlerts reads it (OS-ALERTS).</summary>
		public const string KEY_EXPIRY_ALERT_DAYS="InventoryExpiryAlertDays";
		///<summary>The lead days when the setting has no row.</summary>
		public const int EXPIRY_ALERT_DAYS_DEFAULT=30;

		///<summary>True when the office turned inventory tracking on (KEY_ENABLED). The row exists only once the office saved the settings
		///(SaveSettings); without it tracking is off. Read from the cache: the procedure save path asks for every procedure that becomes complete.
		///</summary>
		public static bool IsEnabled() {
			Meth.NoCheckMiddleTierRole();
			return PIn.Bool(ForkSettings.GetCachedOrDefault(KEY_ENABLED,"0"));
		}

		///<summary>The lead days of the expiring alert (KEY_EXPIRY_ALERT_DAYS); 30 when the row is missing.</summary>
		public static int GetExpiryAlertDays() {
			Meth.NoCheckMiddleTierRole();
			return GetExpiryAlertDaysFromValue(ForkSettings.GetCachedOrDefault(KEY_EXPIRY_ALERT_DAYS,null));
		}

		///<summary>The lead days of a stored value (null: no row, 30).</summary>
		public static int GetExpiryAlertDaysFromValue(string value) {
			if(value==null) {
				return EXPIRY_ALERT_DAYS_DEFAULT;
			}
			return PIn.Int(value,hasExceptions:false);
		}

		///<summary>Supply Inventory, Inventory, Setup: saves the two settings through ForkSettings.Save (Setup; one security-log entry; the preference
		///signal), writing their rows when missing (a database gets them the first time the office saves the settings, so adopting a database adds
		///none). Turning tracking on the first time ever (no row yet) grants Inventory Adjust to every user group that holds Supplier Edit, unless a
		///group has it already (the holders of Inventory Adjust also get the OpenPMS API's inventory alerts, OS-ALERTS). The Setup permission is
		///checked first, so a refused save changes nothing. The caller refreshes the preference (and with it the settings) and security caches.
		///Returns the number of user groups granted Inventory Adjust.</summary>
		public static int SaveSettings(bool isEnabled,int expiryAlertDays) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetInt(MethodBase.GetCurrentMethod(),isEnabled,expiryAlertDays);
			}
			//Security.CurUser gets set on MT by the DtoProcessor. ForkSettings.Save checks it again, but only after the links and the grant below.
			if(!Security.IsAuthorized(EnumPermType.Setup,true)) {
				throw new ApplicationException(Lans.g("ForkSettings","Only a user with this permission can save these settings:")+" "
					+GroupPermissions.GetDesc(EnumPermType.Setup));
			}
			bool isFirstTime=ForkSettings.GetValue(KEY_ENABLED)==null;
			int countGroupsGranted=0;
			bool isGrantedByApi=isEnabled && isFirstTime && Api.SecurityArea.SecurityCalls.IsOn();//MA-ROUTE-SECURITY: with the setting (updateProgramSettings, savePreferences)
			if(isEnabled && isFirstTime && !isGrantedByApi) {
				//The grant first, the preference that turns tracking on last.
				countGroupsGranted=GrantAdjustToSupplierGroups();
			}
			//The program's settings (FORKSET-2): the row is written the first time, updated afterwards; the setting that turns tracking on last.
			ForkSettings.Save(new List<ForkSetting> {
				new ForkSetting { SettingKey=KEY_EXPIRY_ALERT_DAYS,SettingValue=POut.Int(Math.Max(0,expiryAlertDays)) },
				new ForkSetting { SettingKey=KEY_ENABLED,SettingValue=POut.Bool(isEnabled) },
			},EnumPermType.Setup,"");
			if(isGrantedByApi) {
				GroupPermissions.RefreshCache();
				countGroupsGranted=GroupPermissions.GetWhere(x => x.PermType==EnumPermType.InventoryAdjust).Select(x => x.UserGroupNum).Distinct().Count();
			}
			return countGroupsGranted;
		}

		///<summary>Grants Inventory Adjust to every user group that holds Supplier Edit, the people who look after supplies today, unless some group
		///has Inventory Adjust already. Writes a Security Admin audit entry. Returns the number of groups granted.</summary>
		private static int GrantAdjustToSupplierGroups() {
			//Inventory Adjust is one of the program's own permissions: its grants are rows of forkgrouppermission (FORK-ROWS), Supplier Edit's of
			//Open Dental's grouppermission.
			if(PIn.Long(Db.GetCount("SELECT COUNT(*) FROM "+GroupPermissions.GetTableName(EnumPermType.InventoryAdjust)+" WHERE PermType="
				+(int)EnumPermType.InventoryAdjust))>0)
			{
				return 0;
			}
			List<long> listUserGroupNums=Db.GetTable("SELECT DISTINCT UserGroupNum FROM "+GroupPermissions.GetTableName(EnumPermType.SupplierEdit)
				+" WHERE PermType="+(int)EnumPermType.SupplierEdit+" ORDER BY UserGroupNum").Select().Select(x => PIn.Long(x[0].ToString())).ToList();
			foreach(long userGroupNum in listUserGroupNums) {
				GroupPermissions.InsertNoCache(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.InventoryAdjust,FKey=0,
					NewerDate=DateTime.MinValue,NewerDays=0 });
			}
			if(listUserGroupNums.Count>0) {
				SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin,0,"Inventory tracking turned on: Inventory Adjust granted to the "+listUserGroupNums.Count
					+" user group(s) with Supplier Edit ("+string.Join(", ",listUserGroupNums.Select(x => UserGroups.GetGroup(x)?.Description??("user group #"+x)))+").");
			}
			return listUserGroupNums.Count;
		}
		#endregion Settings

		#region Procedure hooks
		///<summary>Called by Procedures.Insert and Procedures.Update (on the server side) after a procedure became complete, its note included. While
		///tracking is on and the code has default materials, records the procedure as awaiting materials. Never deducts, and never throws
		///(RunProcHook): a failure is logged, and the procedure is simply not on the Awaiting Materials list, so nothing is deducted for it, which is
		///never a silent deduction.</summary>
		public static void OnProcSetComplete(Procedure procedure) {
			Meth.NoCheckMiddleTierRole();
			RunProcHook(() => {
				if(!IsEnabled() || procedure==null || procedure.ProcNum==0) {
					return;
				}
				if(!SupplyProcCodes.HasMaterials(procedure.CodeNum)) {
					return;
				}
				SupplyProcPendings.InsertIfMissing(procedure.ProcNum,procedure.PatNum,Security.CurUser?.UserNum??0);
			});
		}

		///<summary>Runs a hook of the procedure save path (OnProcSetComplete, OnProcNoLongerComplete) so that it can never stop a procedure from being
		///saved, deleted or given its note: a fork table that fails (a crashed MyISAM table, a lost connection, a deadlock) also on a database whose
		///office never turned tracking on. A failure is written to the log (folder InventoryTracking) and not thrown. A restore that did not run is
		///put back by the repair (SupplyLedgers.GetProcNumsHeldNotComplete).</summary>
		private static void RunProcHook(Action action) {
			try {
				action();
			}
			catch(Exception ex) {
				ODException.SwallowAnyException(() => Logger.WriteException(ex,"InventoryTracking"));
			}
		}

		///<summary>Called by Procedures.Insert and Procedures.Update in the program, on the calling thread, after a procedure became complete. Raises
		///ProcCompleted always (CH-AUTO-3) and ProcSetComplete while tracking is on.</summary>
		public static void NotifyProcSetComplete(long procNum) {
			Meth.NoCheckMiddleTierRole();
			if(procNum==0) {
				return;
			}
			ProcCompleted?.Invoke(procNum);
			if(!IsEnabled()) {
				return;
			}
			ProcSetComplete?.Invoke(procNum);
		}

		///<summary>For business methods that complete procedures entirely on the Middle Tier server (Procedures.SetCompleteInApptInList,
		///Appointments.CompleteClick): called in the program after the remote call returns, it raises ProcSetComplete (NotifyProcSetComplete) for
		///every procedure of listProceduresAfter that is complete and was not complete in listProceduresBefore (or was not in it).</summary>
		public static void NotifyProcsNowComplete(List<Procedure> listProceduresBefore,List<Procedure> listProceduresAfter) {
			Meth.NoCheckMiddleTierRole();
			if(listProceduresAfter.IsNullOrEmpty()) {//CH-AUTO-3: also while tracking is off (ProcCompleted); ProcSetComplete still only while it is on
				return;
			}
			listProceduresBefore=listProceduresBefore??new List<Procedure>();
			foreach(Procedure procedure in listProceduresAfter) {
				if(procedure==null || procedure.ProcStatus!=ProcStat.C) {
					continue;
				}
				if(listProceduresBefore.Any(x => x!=null && x.ProcNum==procedure.ProcNum && x.ProcStatus==ProcStat.C)) {
					continue;
				}
				NotifyProcSetComplete(procedure.ProcNum);
			}
		}

		///<summary>Called by Procedures.Update when a complete procedure gets another status (after its note is written), and by Procedures.Delete
		///(after the deleted status is written): puts back what the procedure still holds (RestoreForProc) and removes it from the awaiting list. Runs
		///also while tracking is off, so stock stays right. Never throws (RunProcHook): a failure is logged, and what was not put back is put back by
		///the repair, which finds procedures no longer complete that still hold materials.</summary>
		public static void OnProcNoLongerComplete(long procNum,bool isDeleted) {
			Meth.NoCheckMiddleTierRole();
			RunProcHook(() => {
				if(procNum==0 || !IsInstalled()) {
					return;
				}
				RestoreForProc(procNum,isDeleted ? REASON_DELETED : REASON_UNCOMPLETED);
				SupplyProcPendings.DeleteForProcs(new List<long> { procNum });
			});
		}
		#endregion Procedure hooks

		#region Materials of procedures
		///<summary>What the procedures hold now, per supply and lot (Use minus Restore rows). Quantities are positive.</summary>
		public static List<SupplyUsageLine> GetProcMaterials(List<long> listProcNums) {
			Meth.NoCheckMiddleTierRole();
			return SupplyLedgers.GetNetUsage(SupplyLedgers.GetForProcs(listProcNums));
		}

		///<summary>The default materials of each procedure's code, for the Materials used panel: one line per material. The lots are filled in
		///soonest-expiring first (split over lots when one lot does not hold enough; lot 0 when there is no lot with stock), taking into account what
		///an earlier procedure of the list takes. With isLotAuto, only implants get their lots that way (an implant's lot is chosen in the panel and
		///recorded with the procedure); every other material gets lot -1, so its lots are chosen soonest-expiring first from the stock as it is when
		///it is deducted (ConfirmMaterials).</summary>
		public static List<SupplyUsageLine> GetDefaultMaterials(List<Procedure> listProcedures,bool isLotAuto=false) {
			Meth.NoCheckMiddleTierRole();
			List<SupplyUsageLine> listSupplyUsageLines=new List<SupplyUsageLine>();
			List<SupplyProcCode> listSupplyProcCodes=SupplyProcCodes.GetForCodes(listProcedures.Select(x => x.CodeNum).Distinct().ToList());
			List<long> listSupplyNums=listSupplyProcCodes.Select(x => x.SupplyNum).Distinct().ToList();
			List<SupplyLot> listSupplyLots=SupplyLots.GetForSupplies(listSupplyNums,isEmptyIncluded:false);
			List<SupplySetting> listSupplySettings=isLotAuto ? SupplySettings.GetForSupplies(listSupplyNums) : new List<SupplySetting>();
			foreach(Procedure procedure in listProcedures) {
				foreach(SupplyProcCode supplyProcCode in listSupplyProcCodes.FindAll(x => x.CodeNum==procedure.CodeNum)) {
					if(isLotAuto && !(listSupplySettings.Find(x => x.SupplyNum==supplyProcCode.SupplyNum)?.IsImplant??false)) {
						listSupplyUsageLines.Add(new SupplyUsageLine(procedure.ProcNum,supplyProcCode.SupplyNum,-1,Math.Round(supplyProcCode.Quantity,2)));
						continue;
					}
					List<SupplyUsageLine> listAllocated=SupplyLots.AllocateFifo(supplyProcCode.SupplyNum,supplyProcCode.Quantity,listSupplyLots);
					foreach(SupplyUsageLine supplyUsageLine in listAllocated) {
						supplyUsageLine.ProcNum=procedure.ProcNum;
						SupplyLot supplyLot=listSupplyLots.Find(x => x.SupplyLotNum==supplyUsageLine.SupplyLotNum);
						if(supplyLot!=null) {
							supplyLot.QtyOnHand=Math.Round(supplyLot.QtyOnHand-supplyUsageLine.Quantity,2);//Planned for this procedure.
						}
					}
					listSupplyUsageLines.AddRange(listAllocated);
				}
			}
			return listSupplyUsageLines;
		}

		///<summary>Deducts what the user confirmed for the procedures and removes them from the awaiting list. listSupplyUsageLines holds what each
		///procedure should hold in the end, per supply and lot. SupplyLotNum -1 means soonest-expiring first, chosen here from the lots as they are
		///in the database now (ResolveAutoLines), so a panel that was open while another workstation took the last of a lot never takes it again.
		///For each procedure, the difference to what the ledger already holds for it is written: Use rows for more, Restore rows for less. So
		///confirming again after a failure part-way, or opening the panel again for a procedure, never deducts twice. A procedure with no lines is
		///confirmed with no materials. Procedures that are not complete (another workstation changed them) are skipped and returned, also when that
		///happened while this call ran: what it took for them is put back (RestoreForProc).
		///A lot-tracked supply taken from an explicit lot that holds less: the missing quantity is first moved from the supply's stock without a lot
		///into the lot (two Adjust rows), up to what that stock holds, as when the assistant enters the lot number of an implant that came in as an
		///opening balance. An implant taken without a lot (lot 0) needs reasonImplantWithoutLot, which goes to the audit trail; without it nothing
		///is written and an ApplicationException is thrown.</summary>
		public static List<long> ConfirmMaterials(List<long> listProcNums,List<SupplyUsageLine> listSupplyUsageLines,string reasonImplantWithoutLot="") {
			if(listProcNums.IsNullOrEmpty()) {
				return new List<long>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<long>>(MethodBase.GetCurrentMethod(),listProcNums,listSupplyUsageLines,reasonImplantWithoutLot);
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT
				return SupplySaves.ConfirmMaterials(listProcNums,listSupplyUsageLines??new List<SupplyUsageLine>(),reasonImplantWithoutLot??"");
			}
			listSupplyUsageLines=listSupplyUsageLines??new List<SupplyUsageLine>();
			List<long> listProcNumsSkipped=new List<long>();
			List<Procedure> listProcedures=Procedures.GetManyProc(listProcNums,false);
			ActionAfterStatusesRead?.Invoke(listProcNums);
			List<SupplyLedger> listSupplyLedgersProcs=SupplyLedgers.GetForProcs(listProcNums);
			List<SupplyUsageLine> listHeldAll=SupplyLedgers.GetNetUsage(listSupplyLedgersProcs);
			List<long> listSupplyNums=listSupplyUsageLines.Select(x => x.SupplyNum).Concat(listSupplyLedgersProcs.Select(x => x.SupplyNum)).Distinct().ToList();
			List<Supply> listSupplies=Supplies.GetMany(listSupplyNums);
			List<SupplySetting> listSupplySettings=SupplySettings.GetForSupplies(listSupplyNums);
			//The lots as they are now. ResolveAutoLines takes each procedure's draws off before the next procedure's lots are chosen.
			List<SupplyLot> listSupplyLots=SupplyLots.GetForSupplies(listSupplyNums,isEmptyIncluded:true);
			Dictionary<long,double> dictQtyWithoutLotDb=new Dictionary<long,double>();
			List<SupplyLedger> listSupplyLedgersNew=new List<SupplyLedger>();
			List<string> listLogTexts=new List<string>();
			List<long> listProcNumsDone=new List<long>();
			foreach(long procNum in listProcNums.Distinct()) {
				Procedure procedure=listProcedures.Find(x => x.ProcNum==procNum);
				if(procedure==null || procedure.ProcStatus!=ProcStat.C) {
					listProcNumsSkipped.Add(procNum);
					continue;
				}
				List<SupplyLedger> listSupplyLedgersProc=listSupplyLedgersProcs.FindAll(x => x.ProcNum==procNum);
				List<SupplyUsageLine> listHeld=listHeldAll.FindAll(x => x.ProcNum==procNum);
				List<SupplyUsageLine> listLinesProc=listSupplyUsageLines.FindAll(x => x.ProcNum==procNum && Math.Round(x.Quantity,2)>0);
				List<SupplyUsageLine> listWanted=listLinesProc.FindAll(x => x.SupplyLotNum>=0).Select(x => x.Copy()).ToList();
				listWanted.AddRange(ResolveAutoLines(new List<long> { procNum },listLinesProc,listHeld,listSupplyLots));
				List<(long SupplyNum,long SupplyLotNum)> listKeys=listWanted.Select(x => (x.SupplyNum,x.SupplyLotNum))
					.Concat(listHeld.Select(x => (x.SupplyNum,x.SupplyLotNum))).Distinct().ToList();
				List<SupplyLedger> listSupplyLedgersMoves=new List<SupplyLedger>();
				List<SupplyLedger> listSupplyLedgersUses=new List<SupplyLedger>();
				foreach((long supplyNum,long supplyLotNum) in listKeys) {
					double qtyWanted=listWanted.Where(x => x.SupplyNum==supplyNum && x.SupplyLotNum==supplyLotNum).Sum(x => x.Quantity);
					double qtyHeld=listHeld.Where(x => x.SupplyNum==supplyNum && x.SupplyLotNum==supplyLotNum).Sum(x => x.Quantity);
					double qtyDiff=Math.Round(qtyWanted-qtyHeld,2);
					if(qtyDiff==0) {
						continue;
					}
					Supply supply=listSupplies.Find(x => x.SupplyNum==supplyNum);
					SupplySetting supplySetting=listSupplySettings.Find(x => x.SupplyNum==supplyNum)??SupplySettings.CreateDefault(supplyNum);
					string textProc=ProcedureCodes.GetStringProcCode(procedure.CodeNum)+" "+procedure.ProcDate.ToShortDateString();
					if(qtyDiff>0 && supplyLotNum==0 && supplySetting.IsImplant) {
						if(string.IsNullOrWhiteSpace(reasonImplantWithoutLot)) {
							throw new ApplicationException(Lans.g("InventoryTracking","The lot number of an implant is recorded with the procedure. Please enter the lot number from the package of")
								+" "+(supply?.Descript??"")+".");
						}
						listLogTexts.Add("Implant deducted without a lot number: "+(supply?.Descript??"")+" x"+FormatQty(qtyDiff)+", procedure "+textProc
							+". Reason: "+reasonImplantWithoutLot.Trim());
					}
					SupplyLot supplyLot=listSupplyLots.Find(x => x.SupplyLotNum==supplyLotNum);
					if(qtyDiff>0 && supplyLotNum>0 && supplySetting.IsLotTracked && supplyLot!=null && Math.Round(supplyLot.QtyOnHand,2)<0) {
						//The lot holds less than is taken from it now (ResolveAutoLines took this procedure's draws off already).
						double qtyShort=Math.Min(qtyDiff,Math.Round(-supplyLot.QtyOnHand,2));
						if(!dictQtyWithoutLotDb.ContainsKey(supplyNum)) {
							dictQtyWithoutLotDb[supplyNum]=SupplyLedgers.GetSumWithoutLot(supplyNum);
						}
						double qtyWithoutLot=dictQtyWithoutLotDb[supplyNum]+listSupplyLedgersNew.Concat(listSupplyLedgersMoves).Concat(listSupplyLedgersUses)
							.Where(x => x.SupplyNum==supplyNum && x.SupplyLotNum==0).Sum(x => x.Quantity);
						double qtyMove=Math.Round(Math.Min(qtyShort,qtyWithoutLot),2);
						if(qtyMove>0) {
							listSupplyLedgersMoves.Add(NewAdjustRow(supply,supplyNum,0,-qtyMove,REASON_MOVED_TO_LOT));
							listSupplyLedgersMoves.Add(NewAdjustRow(supply,supplyNum,supplyLotNum,qtyMove,REASON_MOVED_TO_LOT));
							supplyLot.QtyOnHand=Math.Round(supplyLot.QtyOnHand+qtyMove,2);
							listLogTexts.Add("Stock without a lot moved into lot "+supplyLot.LotNumber+": "+(supply?.Descript??"")+" x"+FormatQty(qtyMove)
								+", for procedure "+textProc+".");
						}
					}
					SupplyLedger supplyLedger=new SupplyLedger();
					supplyLedger.SupplyNum=supplyNum;
					supplyLedger.SupplyLotNum=supplyLotNum;
					supplyLedger.ProcNum=procNum;
					supplyLedger.PatNum=procedure.PatNum;
					supplyLedger.Quantity=-qtyDiff;
					if(qtyDiff>0) {
						supplyLedger.LedgerType=SupplyLedgerType.Use;
						supplyLedger.UnitCost=supply?.Price??0;
						supplyLedger.Reason="";
					}
					else {
						supplyLedger.LedgerType=SupplyLedgerType.Restore;
						supplyLedger.UnitCost=GetUseCost(listSupplyLedgersProc,supplyNum,supplyLotNum,listSupplies);
						supplyLedger.Reason=REASON_CORRECTED;
					}
					listSupplyLedgersUses.Add(supplyLedger);
				}
				//A move into a lot comes before the Use row that takes from it.
				listSupplyLedgersNew.AddRange(listSupplyLedgersMoves);
				listSupplyLedgersNew.AddRange(listSupplyLedgersUses);
				listProcNumsDone.Add(procNum);
			}
			//Ledger first (it recomputes the counters), the awaiting rows last.
			SupplyLedgers.InsertMany(listSupplyLedgersNew);
			//Another workstation may have un-completed or deleted a procedure after its status was read above; its restore then found nothing of
			//this call's rows to put back. Read the statuses again and put back what this call took for such a procedure.
			List<long> listProcNumsWritten=listSupplyLedgersNew.Where(x => x.ProcNum!=0).Select(x => x.ProcNum).Distinct().ToList();
			if(listProcNumsWritten.Count>0) {
				List<Procedure> listProceduresNow=Procedures.GetManyProc(listProcNumsWritten,false);
				foreach(long procNum in listProcNumsWritten) {
					Procedure procedureNow=listProceduresNow.Find(x => x.ProcNum==procNum);
					if(procedureNow!=null && procedureNow.ProcStatus==ProcStat.C) {
						continue;
					}
					RestoreForProc(procNum,procedureNow==null || procedureNow.ProcStatus==ProcStat.D ? REASON_DELETED : REASON_UNCOMPLETED);
					listProcNumsDone.Remove(procNum);
					listProcNumsSkipped.Add(procNum);
				}
			}
			SupplyProcPendings.DeleteForProcs(listProcNumsDone.Concat(listProcNumsSkipped).ToList());
			foreach(string logText in listLogTexts) {
				RunAfterStockWritten(() => SecurityLogs.MakeLogEntry(EnumPermType.InventoryAdjust,0,logText));
			}
			return listProcNumsSkipped;
		}

		///<summary>Tests only: runs in ConfirmMaterials right after the procedures' statuses were read, to change them as another workstation would.
		///</summary>
		internal static Action<List<long>> ActionAfterStatusesRead;

		///<summary>An Adjust row of the supply and lot at the supply's price.</summary>
		private static SupplyLedger NewAdjustRow(Supply supply,long supplyNum,long supplyLotNum,double qtyChange,string reason) {
			SupplyLedger supplyLedger=new SupplyLedger();
			supplyLedger.SupplyNum=supplyNum;
			supplyLedger.SupplyLotNum=supplyLotNum;
			supplyLedger.LedgerType=SupplyLedgerType.Adjust;
			supplyLedger.Quantity=qtyChange;
			supplyLedger.UnitCost=supply?.Price??0;
			supplyLedger.Reason=reason;
			return supplyLedger;
		}

		///<summary>Runs a follow-up of a stock write that is already done (audit entries, received dates). A failure is written to the log
		///(folder InventoryTracking) and never thrown: the caller must not report a failure for stock that was written, because the window would keep
		///what was entered and posting it again would write it twice.</summary>
		private static void RunAfterStockWritten(Action action) {
			try {
				action();
			}
			catch(Exception ex) {
				ODException.SwallowAnyException(() => Logger.WriteException(ex,"InventoryTracking"));
			}
		}

		///<summary>Chooses the lots of the lines of lot -1 (soonest-expiring first), procedure by procedure in the order of listProcNums, and returns
		///the explicit lines that take their place (with ProcNum; the procedures' lines of explicit lots are not returned). Per procedure and supply,
		///the lines of explicit lots are kept as they are and claim first what the procedure holds of their lots. The quantity of the lines of lot -1
		///then keeps what the procedure holds of the supply beyond that; more is taken soonest-expiring first from what the lots hold (less what
		///explicit lines take from them), and the rest without a lot; less gives back from stock without a lot first, then from the lots that expire
		///last. listHeld: what the procedures hold now (GetProcMaterials). listSupplyLots: the supplies' lots with their stock, empty lots included;
		///it is changed as each procedure draws (its explicit lines too), so a later procedure, or a caller, sees what is left. No database access:
		///ConfirmMaterials passes the lots as they are when it runs, the Materials used panel the lots it read, to show the lots it plans.</summary>
		public static List<SupplyUsageLine> ResolveAutoLines(List<long> listProcNums,List<SupplyUsageLine> listLines,List<SupplyUsageLine> listHeld,
			List<SupplyLot> listSupplyLots)
		{
			Meth.NoCheckMiddleTierRole();
			List<SupplyUsageLine> listAuto=new List<SupplyUsageLine>();
			foreach(long procNum in listProcNums.Distinct()) {
				List<SupplyUsageLine> listLinesProc=listLines.FindAll(x => x.ProcNum==procNum && Math.Round(x.Quantity,2)>0);
				List<SupplyUsageLine> listHeldProc=listHeld.FindAll(x => x.ProcNum==procNum && Math.Round(x.Quantity,2)>0);
				List<SupplyUsageLine> listAutoProc=new List<SupplyUsageLine>();
				foreach(long supplyNum in listLinesProc.Where(x => x.SupplyLotNum==-1).Select(x => x.SupplyNum).Distinct()) {
					double qtyAuto=Math.Round(listLinesProc.Where(x => x.SupplyNum==supplyNum && x.SupplyLotNum==-1).Sum(x => x.Quantity),2);
					List<SupplyUsageLine> listExplicit=listLinesProc.FindAll(x => x.SupplyNum==supplyNum && x.SupplyLotNum>=0);
					//What the procedure holds of the supply that its explicit lines do not claim, and what is free in each lot after the explicit lines.
					List<SupplyLot> listLotsFree=listSupplyLots.FindAll(x => x.SupplyNum==supplyNum).Select(x => x.Copy()).ToList();
					List<SupplyUsageLine> listHeldFree=new List<SupplyUsageLine>();
					List<long> listLotNums=listHeldProc.Where(x => x.SupplyNum==supplyNum).Select(x => x.SupplyLotNum)
						.Concat(listExplicit.Select(x => x.SupplyLotNum)).Distinct().ToList();
					foreach(long supplyLotNum in listLotNums) {
						double qtyHeld=Math.Round(listHeldProc.Where(x => x.SupplyNum==supplyNum && x.SupplyLotNum==supplyLotNum).Sum(x => x.Quantity),2);
						double qtyExplicit=Math.Round(listExplicit.Where(x => x.SupplyLotNum==supplyLotNum).Sum(x => x.Quantity),2);
						if(qtyHeld>qtyExplicit) {
							listHeldFree.Add(new SupplyUsageLine(procNum,supplyNum,supplyLotNum,Math.Round(qtyHeld-qtyExplicit,2)));
							continue;
						}
						SupplyLot supplyLotFree=listLotsFree.Find(x => x.SupplyLotNum==supplyLotNum);
						if(supplyLotFree!=null) {
							supplyLotFree.QtyOnHand=Math.Round(supplyLotFree.QtyOnHand-(qtyExplicit-qtyHeld),2);
						}
					}
					double qtyHeldFree=Math.Round(listHeldFree.Sum(x => x.Quantity),2);
					if(qtyAuto>=qtyHeldFree) {
						listAutoProc.AddRange(listHeldFree);
						List<SupplyUsageLine> listAllocated=SupplyLots.AllocateFifo(supplyNum,Math.Round(qtyAuto-qtyHeldFree,2),listLotsFree);
						listAllocated.ForEach(x => x.ProcNum=procNum);
						listAutoProc.AddRange(listAllocated);
						continue;
					}
					//Less than it holds: give back from stock without a lot first, then from the lots that expire last.
					double qtyGiveBack=Math.Round(qtyHeldFree-qtyAuto,2);
					List<long> listLotNumsOrder=new List<long> { 0 };
					listLotNumsOrder.AddRange(SupplyLots.SortFifo(listSupplyLots.FindAll(x => x.SupplyNum==supplyNum)).Select(x => x.SupplyLotNum).Reverse());
					listLotNumsOrder.AddRange(listHeldFree.Select(x => x.SupplyLotNum).Where(x => !listLotNumsOrder.Contains(x)));//Lots not passed in.
					foreach(long supplyLotNum in listLotNumsOrder) {
						foreach(SupplyUsageLine supplyUsageLine in listHeldFree.FindAll(x => x.SupplyLotNum==supplyLotNum)) {
							double qtyTake=Math.Min(qtyGiveBack,supplyUsageLine.Quantity);
							supplyUsageLine.Quantity=Math.Round(supplyUsageLine.Quantity-qtyTake,2);
							qtyGiveBack=Math.Round(qtyGiveBack-qtyTake,2);
						}
					}
					listAutoProc.AddRange(listHeldFree.FindAll(x => x.Quantity>0));
				}
				//What the procedure takes from each lot beyond what it holds (its explicit and its chosen lines) is no longer there for the next one.
				List<SupplyUsageLine> listWantedProc=listLinesProc.FindAll(x => x.SupplyLotNum>=0).Concat(listAutoProc).ToList();
				foreach(SupplyLot supplyLot in listSupplyLots) {
					double qtyWanted=listWantedProc.Where(x => x.SupplyLotNum==supplyLot.SupplyLotNum).Sum(x => x.Quantity);
					double qtyHeld=listHeldProc.Where(x => x.SupplyLotNum==supplyLot.SupplyLotNum).Sum(x => x.Quantity);
					supplyLot.QtyOnHand=Math.Round(supplyLot.QtyOnHand-(qtyWanted-qtyHeld),2);
				}
				listAuto.AddRange(listAutoProc);
			}
			return listAuto;
		}

		///<summary>The unit cost of the procedure's latest Use row of the supply and lot, or the supply's price.</summary>
		private static double GetUseCost(List<SupplyLedger> listSupplyLedgersProc,long supplyNum,long supplyLotNum,List<Supply> listSupplies) {
			SupplyLedger supplyLedgerUse=listSupplyLedgersProc.LastOrDefault(x => x.LedgerType==SupplyLedgerType.Use && x.SupplyNum==supplyNum
				&& x.SupplyLotNum==supplyLotNum);
			if(supplyLedgerUse!=null) {
				return supplyLedgerUse.UnitCost;
			}
			return listSupplies.Find(x => x.SupplyNum==supplyNum)?.Price??0;
		}

		///<summary>Writes a Restore row for every supply and lot the procedure still holds (the sum of its Use and Restore rows), with the lot it was
		///taken from and its cost. Writes nothing when it holds nothing. Each row is written only while the procedure still holds exactly that
		///(SupplyLedgers.InsertRestoresIfStillHeld), so two workstations putting back the same procedure at the same time put it back once.</summary>
		public static void RestoreForProc(long procNum,string reason) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),procNum,reason);
				return;
			}
			List<SupplyLedger> listSupplyLedgersProc=SupplyLedgers.GetForProcs(new List<long> { procNum });
			List<SupplyUsageLine> listHeld=SupplyLedgers.GetNetUsage(listSupplyLedgersProc).FindAll(x => x.Quantity>0);
			if(listHeld.Count==0) {
				return;
			}
			List<Supply> listSupplies=Supplies.GetMany(listHeld.Select(x => x.SupplyNum).Distinct().ToList());
			List<SupplyLedger> listSupplyLedgersNew=new List<SupplyLedger>();
			foreach(SupplyUsageLine supplyUsageLine in listHeld) {
				SupplyLedger supplyLedger=new SupplyLedger();
				supplyLedger.SupplyNum=supplyUsageLine.SupplyNum;
				supplyLedger.SupplyLotNum=supplyUsageLine.SupplyLotNum;
				supplyLedger.LedgerType=SupplyLedgerType.Restore;
				supplyLedger.Quantity=supplyUsageLine.Quantity;
				supplyLedger.UnitCost=GetUseCost(listSupplyLedgersProc,supplyUsageLine.SupplyNum,supplyUsageLine.SupplyLotNum,listSupplies);
				supplyLedger.ProcNum=procNum;
				supplyLedger.PatNum=listSupplyLedgersProc.First(x => x.SupplyNum==supplyUsageLine.SupplyNum).PatNum;
				supplyLedger.Reason=reason;
				listSupplyLedgersNew.Add(supplyLedger);
			}
			SupplyLedgers.InsertRestoresIfStillHeld(listSupplyLedgersNew);
		}
		#endregion Materials of procedures

		#region Receiving, counts, adjustments, dispensing, repair
		///<summary>Receives order items: one Receive row per line at the order item's price, in the lot of the line's lot number (found or created)
		///or without a lot. Then sets an order item's received date when it is fully received, and the order's when every item is. Writes a Supply
		///Purchases audit entry per order. Returns the ledger rows.</summary>
		public static List<SupplyLedger> Receive(List<SupplyReceiveLine> listSupplyReceiveLines) {
			if(listSupplyReceiveLines.IsNullOrEmpty()) {
				return new List<SupplyLedger>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<SupplyLedger>>(MethodBase.GetCurrentMethod(),listSupplyReceiveLines);
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT
				SupplySaves.Receive(listSupplyReceiveLines);
				return new List<SupplyLedger>();//no caller reads them; the window loads the order again
			}
			List<SupplyLedger> listSupplyLedgers=new List<SupplyLedger>();
			List<SupplyOrderItem> listSupplyOrderItems=new List<SupplyOrderItem>();
			foreach(SupplyReceiveLine supplyReceiveLine in listSupplyReceiveLines.Where(x => Math.Round(x.Quantity,2)!=0)) {
				SupplyOrderItem supplyOrderItem=listSupplyOrderItems.Find(x => x.SupplyOrderItemNum==supplyReceiveLine.SupplyOrderItemNum);
				if(supplyOrderItem==null) {
					supplyOrderItem=SupplyOrderItems.SelectOne(supplyReceiveLine.SupplyOrderItemNum);
					if(supplyOrderItem==null) {
						throw new ApplicationException(Lans.g("InventoryTracking","An order item was deleted by another user."));
					}
					listSupplyOrderItems.Add(supplyOrderItem);
				}
				long supplyLotNum=0;
				if(!string.IsNullOrWhiteSpace(supplyReceiveLine.LotNumber)) {
					supplyLotNum=SupplyLots.GetOrInsert(supplyOrderItem.SupplyNum,supplyReceiveLine.LotNumber,supplyReceiveLine.DateExpiry,
						supplyOrderItem.SupplyOrderItemNum).SupplyLotNum;
				}
				SupplyLedger supplyLedger=new SupplyLedger();
				supplyLedger.SupplyNum=supplyOrderItem.SupplyNum;
				supplyLedger.SupplyLotNum=supplyLotNum;
				supplyLedger.LedgerType=SupplyLedgerType.Receive;
				supplyLedger.Quantity=supplyReceiveLine.Quantity;
				supplyLedger.UnitCost=supplyOrderItem.Price;
				supplyLedger.SupplyOrderItemNum=supplyOrderItem.SupplyOrderItemNum;
				supplyLedger.Reason="";
				listSupplyLedgers.Add(supplyLedger);
			}
			SupplyLedgers.InsertMany(listSupplyLedgers);
			//Stock is written. What follows (received dates, the audit entry) can still fail, but must never make this call report a failure: the
			//window would keep what was entered, and posting it again would receive it twice. A failure is logged; a date that was not set is set by
			//the next receipt of the order.
			RunAfterStockWritten(() => SetReceivedDatesOfItems(listSupplyOrderItems));
			foreach(long supplyOrderNum in listSupplyOrderItems.Select(x => x.SupplyOrderNum).Distinct()) {
				RunAfterStockWritten(() => FinishOrderReceipt(supplyOrderNum,listSupplyLedgers));
			}
			return listSupplyLedgers;
		}

		///<summary>Sets the received date of each order item that is now fully received, from every receipt of the items (other workstations' too).
		///</summary>
		private static void SetReceivedDatesOfItems(List<SupplyOrderItem> listSupplyOrderItems) {
			List<SupplyLedger> listSupplyLedgersReceived=SupplyLedgers.GetReceiptsForOrderItems(listSupplyOrderItems.Select(x => x.SupplyOrderItemNum).ToList());
			foreach(SupplyOrderItem supplyOrderItem in listSupplyOrderItems) {
				double qtyReceived=listSupplyLedgersReceived.Where(x => x.SupplyOrderItemNum==supplyOrderItem.SupplyOrderItemNum).Sum(x => x.Quantity);
				if(supplyOrderItem.DateReceived.Year<1880 && Math.Round(qtyReceived,2)>=supplyOrderItem.Qty) {
					supplyOrderItem.DateReceived=DateTime.Today;
					SupplyOrderItems.Update(supplyOrderItem);
				}
			}
		}

		///<summary>The Supply Purchases audit entry of a receipt of the order, then the order's received date when every item is received.</summary>
		private static void FinishOrderReceipt(long supplyOrderNum,List<SupplyLedger> listSupplyLedgers) {
			SupplyOrder supplyOrder=SupplyOrders.GetOne(supplyOrderNum);
			if(supplyOrder==null) {
				return;
			}
			List<SupplyOrderItem> listItemsOrder=SupplyOrderItems.GetSupplyItemsForOrder(supplyOrderNum);
			int countLines=listSupplyLedgers.Count(x => listItemsOrder.Any(y => y.SupplyOrderItemNum==x.SupplyOrderItemNum));
			SecurityLogs.MakeLogEntry(EnumPermType.SupplyPurchases,0,"Order received: "+countLines+" line(s), supplier "
				+Suppliers.GetOne(supplyOrder.SupplierNum)?.Name+", order of "+(supplyOrder.IsPending() ? "(not placed)" : supplyOrder.DatePlaced.ToShortDateString()));
			if(supplyOrder.DateReceived.Year<1880 && listItemsOrder.All(x => x.DateReceived.Year>1880)) {
				supplyOrder.DateReceived=DateTime.Today;
				SupplyOrders.Update(supplyOrder);
			}
		}

		///<summary>Posts a stock count: for every line whose counted quantity differs from the quantity the program had when the line was counted, a
		///CountAdjust row of the difference, so that procedures completed during the count are not counted twice. A line with a lot number and no
		///SupplyLotNum is a lot found in the count: it is found or created. Each row names its saved line (SupplyLedger.SupplyCountLineNum, 0 for a
		///line that is not saved) in its own INSERT, so after a post that failed part-way the count knows which lines were adjusted. Writes an
		///Inventory Adjust audit entry per adjusted line. The reason is required. Returns the number of adjusted lines. The window posts the
		///office's saved count through PostOpenCount, which calls this.</summary>
		public static int PostCount(List<SupplyCountLine> listSupplyCountLines,string reason) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetInt(MethodBase.GetCurrentMethod(),listSupplyCountLines,reason);
			}
			SupplyCalls.CheckDirect("InventoryTracking.PostCount");//routed, PostOpenCount
			if(string.IsNullOrWhiteSpace(reason)) {
				throw new ApplicationException(Lans.g("InventoryTracking","A reason is required."));
			}
			List<SupplyLedger> listSupplyLedgers=new List<SupplyLedger>();
			List<string> listLogTexts=new List<string>();
			List<Supply> listSupplies=Supplies.GetMany(listSupplyCountLines.Select(x => x.SupplyNum).Distinct().ToList());
			foreach(SupplyCountLine supplyCountLine in listSupplyCountLines) {
				double qtyDiff=Math.Round(supplyCountLine.QtyCounted-supplyCountLine.QtyProgram,2);
				if(qtyDiff==0) {
					continue;
				}
				Supply supply=listSupplies.Find(x => x.SupplyNum==supplyCountLine.SupplyNum);
				if(supply==null) {
					continue;//Deleted by another user since it was counted.
				}
				long supplyLotNum=supplyCountLine.SupplyLotNum;
				string lotNumber=supplyCountLine.LotNumber??"";
				if(supplyLotNum==0 && !string.IsNullOrWhiteSpace(lotNumber)) {
					supplyLotNum=SupplyLots.GetOrInsert(supply.SupplyNum,lotNumber,supplyCountLine.DateExpiry,0).SupplyLotNum;
				}
				SupplyLedger supplyLedger=new SupplyLedger();
				supplyLedger.SupplyNum=supply.SupplyNum;
				supplyLedger.SupplyLotNum=supplyLotNum;
				supplyLedger.LedgerType=SupplyLedgerType.CountAdjust;
				supplyLedger.Quantity=qtyDiff;
				supplyLedger.UnitCost=supply.Price;
				supplyLedger.Reason=reason.Trim();
				supplyLedger.SupplyCountLineNum=supplyCountLine.SupplyCountLineNum;
				listSupplyLedgers.Add(supplyLedger);
				listLogTexts.Add("Stock count: "+supply.Descript+(lotNumber=="" ? "" : ", lot "+lotNumber)+": program had "+FormatQty(supplyCountLine.QtyProgram)
					+", counted "+FormatQty(supplyCountLine.QtyCounted)+", adjusted by "+FormatQtySigned(qtyDiff)+". Reason: "+reason.Trim());
			}
			SupplyLedgers.InsertMany(listSupplyLedgers);
			//Stock is written: the audit entries never make this call report a failure (posting again would adjust twice).
			foreach(string logText in listLogTexts) {
				RunAfterStockWritten(() => SecurityLogs.MakeLogEntry(EnumPermType.InventoryAdjust,0,logText));
			}
			return listSupplyLedgers.Count;
		}

		///<summary>The program's quantity of a stock count line: the stock of the lot (supplyLotNum>0) or of the supply's stock without a lot (0), from
		///the ledger, never from the counters. A counter is brought up to date only at the end of a stock write (SupplyLedgers.InsertMany), so after a
		///write that failed part-way it can still hold the quantity from before; a count compared with it would write the same difference twice.
		///Rounded to 2 decimals.</summary>
		public static double GetQtyProgram(long supplyNum,long supplyLotNum) {
			Meth.NoCheckMiddleTierRole();
			if(supplyLotNum>0) {
				return Math.Round(SupplyLedgers.GetSumForLot(supplyLotNum),2);
			}
			return Math.Round(SupplyLedgers.GetSumWithoutLot(supplyNum),2);
		}

		///<summary>The lines a stock count starts with for the supply, each with the program's quantity from the ledger (GetQtyProgram's rule): one per
		///lot whose stock is not 0, negative lots too (a lot taken past its stock, a lot number entered from the package, two workstations taking the
		///last unit), so that counting it corrects it; soonest-expiring first. Then one line for the stock without a lot when there is some, or when
		///the supply is not tracked by lot, or when no lot has a line. QtyCounted is 0.</summary>
		public static List<SupplyCountLine> GetCountLines(long supplyNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<SupplyCountLine>>(MethodBase.GetCurrentMethod(),supplyNum);
			}
			bool isLotTracked=SupplySettings.GetForSupply(supplyNum).IsLotTracked;
			SerializableDictionary<long,double> dictQtyByLot=SupplyLedgers.GetSumsByLot(supplyNum);
			List<SupplyCountLine> listSupplyCountLines=new List<SupplyCountLine>();
			foreach(SupplyLot supplyLot in SupplyLots.GetForSupply(supplyNum,isEmptyIncluded:true)) {
				double qtyLot=Math.Round(dictQtyByLot.TryGetValue(supplyLot.SupplyLotNum,out double qty) ? qty : 0,2);
				if(qtyLot==0) {
					continue;
				}
				listSupplyCountLines.Add(new SupplyCountLine { SupplyNum=supplyNum,SupplyLotNum=supplyLot.SupplyLotNum,LotNumber=supplyLot.LotNumber,
					DateExpiry=supplyLot.DateExpiry,QtyProgram=qtyLot });
			}
			double qtyWithoutLot=Math.Round(dictQtyByLot.TryGetValue(0,out double qtyNoLot) ? qtyNoLot : 0,2);
			if(qtyWithoutLot!=0 || !isLotTracked || listSupplyCountLines.Count==0) {
				listSupplyCountLines.Add(new SupplyCountLine { SupplyNum=supplyNum,QtyProgram=qtyWithoutLot });
			}
			return listSupplyCountLines;
		}

		///<summary>A manual adjustment of the supply (and lot) by qtyChange, with a reason (required), and an Inventory Adjust audit entry.</summary>
		public static void Adjust(long supplyNum,long supplyLotNum,double qtyChange,string reason) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),supplyNum,supplyLotNum,qtyChange,reason);
				return;
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT
				SupplySaves.Adjust(supplyNum,supplyLotNum,qtyChange,reason);
				return;
			}
			if(string.IsNullOrWhiteSpace(reason)) {
				throw new ApplicationException(Lans.g("InventoryTracking","A reason is required."));
			}
			qtyChange=Math.Round(qtyChange,2);
			if(qtyChange==0) {
				return;
			}
			Supply supply=Supplies.GetSupply(supplyNum);
			if(supply==null) {
				throw new ApplicationException(Lans.g("InventoryTracking","The supply was deleted by another user."));
			}
			string lotNumber="";
			if(supplyLotNum!=0) {
				lotNumber=SupplyLots.GetMany(new List<long> { supplyLotNum }).FirstOrDefault()?.LotNumber??"";
			}
			SupplyLedger supplyLedger=new SupplyLedger();
			supplyLedger.SupplyNum=supplyNum;
			supplyLedger.SupplyLotNum=supplyLotNum;
			supplyLedger.LedgerType=SupplyLedgerType.Adjust;
			supplyLedger.Quantity=qtyChange;
			supplyLedger.UnitCost=supply.Price;
			supplyLedger.Reason=reason.Trim();
			SupplyLedgers.InsertMany(new List<SupplyLedger> { supplyLedger });
			//Stock is written: the audit entry never makes this call report a failure (saving again would adjust twice).
			RunAfterStockWritten(() => SecurityLogs.MakeLogEntry(EnumPermType.InventoryAdjust,0,"Stock adjusted: "+supply.Descript
				+(lotNumber=="" ? "" : ", lot "+lotNumber)+" by "+FormatQtySigned(qtyChange)+". Reason: "+reason.Trim()));
		}

		///<summary>The On Hand field of the supply windows, edited while tracking is off: an Adjust row of the difference between the new value and
		///the ledger now (stock without a lot), and an Inventory Adjust audit entry. Does nothing when there is no difference.</summary>
		public static void SetOnHand(long supplyNum,double qtyOnHandNew) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),supplyNum,qtyOnHandNew);
				return;
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT
				SupplySaves.SetOnHand(supplyNum,qtyOnHandNew);
				return;
			}
			if(!IsInstalled()) {//A database without the inventory tables: as before.
				Db.NonQ("UPDATE supply SET LevelOnHand="+POut.Float((float)qtyOnHandNew)+" WHERE SupplyNum="+POut.Long(supplyNum));
				return;
			}
			double qtyChange=Math.Round(qtyOnHandNew-SupplyLedgers.GetSumForSupply(supplyNum),2);
			if(qtyChange==0) {
				return;
			}
			Adjust(supplyNum,0,qtyChange,REASON_ON_HAND_EDITED);
		}

		///<summary>Called by DispSupplies.Insert: while tracking is on, a Dispense row for the dispensed quantity.</summary>
		public static void OnDispensed(DispSupply dispSupply) {
			Meth.NoCheckMiddleTierRole();
			if(!IsEnabled() || dispSupply.SupplyNum==0 || Math.Round(dispSupply.DispQuantity,2)==0) {
				return;
			}
			Supply supply=Supplies.GetSupply(dispSupply.SupplyNum);
			SupplyLedger supplyLedger=new SupplyLedger();
			supplyLedger.SupplyNum=dispSupply.SupplyNum;
			supplyLedger.LedgerType=SupplyLedgerType.Dispense;
			supplyLedger.Quantity=-dispSupply.DispQuantity;
			supplyLedger.UnitCost=supply?.Price??0;
			supplyLedger.DispSupplyNum=dispSupply.DispSupplyNum;
			supplyLedger.Reason=REASON_DISPENSED;
			SupplyLedgers.InsertMany(new List<SupplyLedger> { supplyLedger });
		}

		///<summary>The repair. First puts back what procedures that are no longer complete (or no longer exist) still hold
		///(SupplyLedgers.GetProcNumsHeldNotComplete, RestoreForProc): left by a failure between a procedure's status write and its restore, or by
		///another workstation un-completing a procedure while its materials were confirmed. Then removes the awaiting rows of procedures that are
		///no longer complete, recomputes every supply's and lot's stock from the ledger (SupplyLedgers.RecomputeAll), writes an Inventory Adjust audit
		///entry. Safe at any time.</summary>
		public static SupplyRepairResult Repair() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<SupplyRepairResult>(MethodBase.GetCurrentMethod());
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT
				return SupplySaves.Repair();
			}
			List<long> listProcNums=SupplyLedgers.GetProcNumsHeldNotComplete();
			foreach(long procNum in listProcNums) {
				RestoreForProc(procNum,REASON_REPAIRED);
			}
			long countAwaiting=SupplyProcPendings.DeleteNotComplete();
			SupplyRepairResult supplyRepairResult=SupplyLedgers.RecomputeAll();
			supplyRepairResult.CountProcs=listProcNums.Count;
			supplyRepairResult.CountAwaiting=countAwaiting;
			SecurityLogs.MakeLogEntry(EnumPermType.InventoryAdjust,0,"Stock repaired from the ledger: "+supplyRepairResult.CountSupplies+" supply(ies) and "
				+supplyRepairResult.CountLots+" lot(s) changed, "+supplyRepairResult.CountProcs+" procedure(s) no longer complete put back"
				+(listProcNums.Count==0 ? "" : " (ProcNum "+string.Join(", ",listProcNums)+")")+", "+countAwaiting+" awaiting row(s) removed.");
			return supplyRepairResult;
		}

		///<summary>A quantity for display and audit text: up to 2 decimals, no trailing zeros.</summary>
		public static string FormatQty(double qty) {
			Meth.NoCheckMiddleTierRole();
			return Math.Round(qty,2).ToStringNetFx("0.##");
		}

		private static string FormatQtySigned(double qty) {
			return (qty>0 ? "+" : "")+FormatQty(qty);
		}
		#endregion Receiving, counts, adjustments, dispensing, repair

		#region Saved stock counts
		///<summary>A count that is Posting longer than this many minutes after its post began is taken for a post that did not finish (a crash, a lost
		///connection, a power cut), and ResumeCount may open it again. Before that another workstation may still be posting it.</summary>
		public const int MINUTES_POST_STALE=5;

		///<summary>The office's open count (Open or Posting), or null when none is open (docs/specs/inventory-tracking.md, 2.7).</summary>
		public static SupplyCount GetOpenCount() {
			Meth.NoCheckMiddleTierRole();
			return SupplyCounts.GetOpen();
		}

		///<summary>What Supply Inventory shows about the open count: who started it, when, how many lines, and whether its post runs or did not
		///finish. Null when no count is open.</summary>
		public static string GetOpenCountDescription() {
			Meth.NoCheckMiddleTierRole();
			return SupplyReads.GetCountOpen(hasLines:false).Description;
		}

		internal static string GetCountDescription(SupplyCount supplyCount) {
			if(supplyCount==null) {
				return null;
			}
			return GetCountDescription(supplyCount,SupplyCountLines.GetCountForCount(supplyCount.SupplyCountNum),
				supplyCount.CountStatus==SupplyCountStatus.Posting && SupplyCounts.IsPostingOlderThan(supplyCount.SupplyCountNum,MINUTES_POST_STALE));
		}

		///<summary>isPostStopped: it is Posting for so long that its post did not finish.</summary>
		internal static string GetCountDescription(SupplyCount supplyCount,long countLines,bool isPostStopped) {
			string text=Lans.g("InventoryTracking","Stock count open: started by")+" "+Userods.GetName(supplyCount.UserNum)+" "+Lans.g("InventoryTracking","on")+" "
				+supplyCount.DateTimeEntry.ToShortDateString()+" "+supplyCount.DateTimeEntry.ToShortTimeString()+", "+countLines+" "+Lans.g("InventoryTracking","line(s).");
			if(supplyCount.CountStatus==SupplyCountStatus.Posting) {
				if(isPostStopped) {
					text+=" "+Lans.g("InventoryTracking","Its post did not finish: resume it to post it again or to discard it.");
				}
				else {
					text+=" "+Lans.g("InventoryTracking","It is being posted now.");
				}
			}
			return text;
		}

		///<summary>The count's saved lines, in the order they were first counted, with the lot number and expiry date of existing lots filled in from
		///supplylot.</summary>
		public static List<SupplyCountLine> GetSavedCountLines(long supplyCountNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<SupplyCountLine>>(MethodBase.GetCurrentMethod(),supplyCountNum);
			}
			List<SupplyCountLine> listSupplyCountLines=SupplyCountLines.GetForCount(supplyCountNum);
			FillLotsOfLines(listSupplyCountLines);
			return listSupplyCountLines;
		}

		///<summary>Saved lines keep the lot number and expiry date only of a lot found in the count; an existing lot's are read from supplylot.</summary>
		private static void FillLotsOfLines(List<SupplyCountLine> listSupplyCountLines) {
			List<SupplyLot> listSupplyLots=SupplyLots.GetMany(listSupplyCountLines.Where(x => x.SupplyLotNum>0).Select(x => x.SupplyLotNum).Distinct().ToList());
			foreach(SupplyCountLine supplyCountLine in listSupplyCountLines.Where(x => x.SupplyLotNum>0)) {
				SupplyLot supplyLot=listSupplyLots.Find(x => x.SupplyLotNum==supplyCountLine.SupplyLotNum);
				if(supplyLot!=null) {
					supplyCountLine.LotNumber=supplyLot.LotNumber;
					supplyCountLine.DateExpiry=supplyLot.DateExpiry;
				}
			}
		}

		///<summary>The supply's lot with this lot number (ignoring case and blanks around it), or null.</summary>
		private static SupplyLot FindLotByNumber(long supplyNum,string lotNumber) {
			return SupplyLots.GetForSupply(supplyNum,isEmptyIncluded:true)
				.Find(x => string.Equals((x.LotNumber??"").Trim(),(lotNumber??"").Trim(),StringComparison.OrdinalIgnoreCase));
		}

		///<summary>Saves one counted line as soon as it is counted, into the count the window shows (supplyCountLine.SupplyCountNum), or, when the
		///window shows none (0), into the office's open count, starting one when none is open (SupplyCounts.InsertOpenIfNone; two workstations
		///starting at once share one). The line is the supply and its lot (SupplyLotNum), or a lot found in the count (SupplyLotNum 0 and LotNumber,
		///with DateExpiry), or stock without a lot. A lot found in the count whose number is a lot of the supply by now is saved as that lot. The
		///line gets a new snapshot of the program's quantity, read from the ledger now (GetQtyProgram; 0 for a lot found in the count), and replaces
		///the count's earlier line of the same supply and lot; QtyCounted replaces its counted quantity, or with isAdded (a scan) is added to it in
		///the same statement (SupplyCountLines.Upsert). Throws when the count is being posted or was closed by another workstation meanwhile: the
		///line is then not saved (never moved into a new count without a word), and the window says so. Returns the line as saved, with the lot
		///number and expiry date of an existing lot filled in.</summary>
		public static SupplyCountLine SaveCountLine(SupplyCountLine supplyCountLine,bool isAdded) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<SupplyCountLine>(MethodBase.GetCurrentMethod(),supplyCountLine,isAdded);
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT
				return SupplySaves.SaveCountLine(supplyCountLine,isAdded);
			}
			double qtyCounted=Math.Round(supplyCountLine.QtyCounted,2);
			if(qtyCounted<0 || (isAdded && qtyCounted==0)) {
				throw new ApplicationException(Lans.g("InventoryTracking","Please enter a quantity of 0 or more."));
			}
			Supply supply=Supplies.GetSupply(supplyCountLine.SupplyNum);
			if(supply==null) {
				throw new ApplicationException(Lans.g("InventoryTracking","The supply was deleted by another user."));
			}
			long userNum=Security.CurUser?.UserNum??0;
			SupplyCount supplyCount;
			if(supplyCountLine.SupplyCountNum>0) {
				supplyCount=SupplyCounts.GetOne(supplyCountLine.SupplyCountNum);//Whether it is still open, the statement below checks.
				if(supplyCount==null) {
					throw new ApplicationException(Lans.g("InventoryTracking","The stock count was posted or discarded by another user, or is being posted. "
						+"This line was not saved."));
				}
			}
			else {
				supplyCount=SupplyCounts.InsertOpenIfNone(userNum);
				if(supplyCount==null) {
					throw new ApplicationException(Lans.g("InventoryTracking","The stock count is being posted, or its post did not finish. Open Supply Inventory "
						+"to resume it."));
				}
			}
			SupplyCountLine supplyCountLineSave=new SupplyCountLine();
			supplyCountLineSave.SupplyCountNum=supplyCount.SupplyCountNum;
			supplyCountLineSave.SupplyNum=supply.SupplyNum;
			supplyCountLineSave.SupplyLotNum=Math.Max(0,supplyCountLine.SupplyLotNum);
			supplyCountLineSave.LotNumber="";
			supplyCountLineSave.DateExpiry=DateTime.MinValue;
			string lotNumber=(supplyCountLine.LotNumber??"").Trim();
			if(supplyCountLineSave.SupplyLotNum==0 && lotNumber!="") {
				SupplyLot supplyLotFound=FindLotByNumber(supply.SupplyNum,lotNumber);
				if(supplyLotFound==null) {
					supplyCountLineSave.LotNumber=lotNumber;
					supplyCountLineSave.DateExpiry=supplyCountLine.DateExpiry.Year>1880 ? supplyCountLine.DateExpiry.Date : DateTime.MinValue;
				}
				else {
					supplyCountLineSave.SupplyLotNum=supplyLotFound.SupplyLotNum;
				}
			}
			if(supplyCountLineSave.SupplyLotNum>0) {
				SupplyLot supplyLot=SupplyLots.GetMany(new List<long> { supplyCountLineSave.SupplyLotNum }).FirstOrDefault();
				if(supplyLot==null || supplyLot.SupplyNum!=supply.SupplyNum) {
					throw new ApplicationException(Lans.g("InventoryTracking","The lot is not a lot of this supply."));
				}
				if(!string.IsNullOrWhiteSpace(supplyLot.LotNumber)) {
					//The lot's earlier line from when it was a lot found in the count (it was received since) becomes this lot's line.
					SupplyCountLines.MoveLotFound(supplyCount.SupplyCountNum,supply.SupplyNum,supplyLot.LotNumber,supplyLot.SupplyLotNum,SupplyCountStatus.Open);
				}
			}
			supplyCountLineSave.QtyProgram=supplyCountLineSave.IsLotFound() ? 0 : GetQtyProgram(supply.SupplyNum,supplyCountLineSave.SupplyLotNum);
			supplyCountLineSave.QtyCounted=qtyCounted;
			supplyCountLineSave.UserNum=userNum;
			long countRows=SupplyCountLines.Upsert(supplyCountLineSave,isAdded);
			if(countRows==0 && SupplyCounts.GetOne(supplyCount.SupplyCountNum)?.CountStatus!=SupplyCountStatus.Open) {
				throw new ApplicationException(Lans.g("InventoryTracking","The stock count was posted or discarded by another user, or is being posted. "
					+"This line was not saved."));
			}
			SupplyCountLine supplyCountLineSaved=SupplyCountLines.GetByKey(supplyCount.SupplyCountNum,supply.SupplyNum,supplyCountLineSave.SupplyLotNum,
				supplyCountLineSave.LotNumber);
			if(supplyCountLineSaved==null) {
				throw new ApplicationException(Lans.g("InventoryTracking","Another user removed this line at the same moment. Count it again."));
			}
			FillLotsOfLines(new List<SupplyCountLine> { supplyCountLineSaved });
			return supplyCountLineSaved;
		}

		///<summary>Removes a saved line from the open count (Remove, or a counted quantity cleared). Nothing happens when another workstation removed it
		///already. Throws when its count is no longer open.</summary>
		public static void DeleteCountLine(long supplyCountLineNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),supplyCountLineNum);
				return;
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT
				SupplySaves.DeleteCountLine(supplyCountLineNum);
				return;
			}
			if(SupplyCountLines.DeleteWhileOpen(supplyCountLineNum)>0) {
				return;
			}
			if(SupplyCountLines.GetOne(supplyCountLineNum)!=null) {
				throw new ApplicationException(Lans.g("InventoryTracking","The stock count was posted or discarded by another user, or is being posted."));
			}
		}

		///<summary>Posts the open count (Inventory Adjust; the reason is required), exactly as an unsaved count is posted (PostCount: a CountAdjust row
		///of the difference to each line's snapshot, an Inventory Adjust audit entry per adjusted line), and closes it. First marks the count Posting in
		///one UPDATE ... WHERE CountStatus=Open, so of two workstations posting it only one does, and no line can be saved into it any more; then reads
		///its lines, writes the adjustments, each naming its line, and marks it Posted. When the post fails, wherever it fails, the count is opened
		///again (ReopenAfterFailedPost): the lines it adjusted take their adjustment into their snapshot, the others keep the snapshot of when they
		///were counted, so posting again writes only what the failed post did not. If even that fails, the count stays Posting and is resumed later
		///(ResumeCount). Returns the number of adjusted lines.</summary>
		public static int PostOpenCount(long supplyCountNum,string reason) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetInt(MethodBase.GetCurrentMethod(),supplyCountNum,reason);
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT
				return SupplySaves.PostCount(supplyCountNum,reason);
			}
			if(string.IsNullOrWhiteSpace(reason)) {
				throw new ApplicationException(Lans.g("InventoryTracking","A reason is required."));
			}
			if(SupplyCountLines.GetCountForCount(supplyCountNum)==0) {
				throw new ApplicationException(Lans.g("InventoryTracking","Nothing is counted yet."));
			}
			long userNum=Security.CurUser?.UserNum??0;
			if(!SupplyCounts.SetStatus(supplyCountNum,SupplyCountStatus.Open,SupplyCountStatus.Posting,userNum,reason)) {
				throw new ApplicationException(Lans.g("InventoryTracking","The stock count was posted or discarded by another user, or is being posted."));
			}
			int countAdjusted;
			try {
				List<SupplyCountLine> listSupplyCountLines=GetSavedCountLines(supplyCountNum);//Every line: none can be saved into it now.
				countAdjusted=PostCount(listSupplyCountLines,reason);
				ActionAfterCountPosted?.Invoke(supplyCountNum);
			}
			catch(Exception) {
				try {
					ReopenAfterFailedPost(supplyCountNum);
				}
				catch(Exception exReopen) {
					//The count stays Posting; ResumeCount opens it again later. The caller gets the post's own failure.
					ODException.SwallowAnyException(() => Logger.WriteException(exReopen,"InventoryTracking"));
				}
				throw;
			}
			//Stock is written: closing the count never makes this call report a failure (posting again would adjust twice). A count this leaves
			//Posting is resumed later, where every line takes the adjustment it got into its snapshot, so posting it then writes nothing more.
			RunAfterStockWritten(() => SupplyCounts.SetPosted(supplyCountNum));
			return countAdjusted;
		}

		///<summary>Tests only: runs in PostOpenCount right after the count's adjustments were written, to fail there as a lost connection or a crash
		///would.</summary>
		internal static Action<long> ActionAfterCountPosted;

		///<summary>Opens a Posting count again after a post that failed or did not finish, wherever it stopped: before any ledger row, part-way, or
		///after every row. A snapshot is never read again: a saved count can stay open for days, and the program's quantity of today has the stock
		///used since the line was counted in it, which posting again would count a second time. Instead each line takes the CountAdjust rows the post
		///wrote for it (supplyledger.SupplyCountLineNum) into its snapshot (SupplyCountLines.TakeAdjustmentsIntoSnapshotsWhilePosting): a line the post
		///adjusted shows no difference any more, and every other line keeps the program's quantity of when it was counted. Then LevelOnHand and
		///QtyOnHand of the count's supplies and lots become what they must be, the sums of the ledger: the post may have stopped after its rows and
		///before it set them, and posting again writes no row that would. Then a lot found in the
		///count that exists by now (the post created it) becomes that lot's line, keeping its snapshot. So posting again writes exactly what the
		///failed post did not, as an uninterrupted count would have. Running it again changes nothing; the count stays Posting when it fails part-way.
		///</summary>
		private static void ReopenAfterFailedPost(long supplyCountNum) {
			SupplyCountLines.TakeAdjustmentsIntoSnapshotsWhilePosting(supplyCountNum);
			List<SupplyCountLine> listSupplyCountLines=SupplyCountLines.GetForCount(supplyCountNum);
			List<SupplyLedger> listSupplyLedgers=SupplyLedgers.GetForCountLines(listSupplyCountLines.Select(x => x.SupplyCountLineNum).ToList());
			SupplyLedgers.RecomputeForSupplies(listSupplyCountLines.Select(x => x.SupplyNum).Concat(listSupplyLedgers.Select(x => x.SupplyNum)).Distinct().ToList());
			SupplyLedgers.RecomputeForLots(listSupplyCountLines.Select(x => x.SupplyLotNum).Concat(listSupplyLedgers.Select(x => x.SupplyLotNum))
				.Where(x => x>0).Distinct().ToList());
			foreach(SupplyCountLine supplyCountLine in listSupplyCountLines.Where(x => x.IsLotFound())) {
				SupplyLot supplyLot=FindLotByNumber(supplyCountLine.SupplyNum,supplyCountLine.LotNumber);
				if(supplyLot!=null) {
					SupplyCountLines.MoveLotFound(supplyCountNum,supplyCountLine.SupplyNum,supplyCountLine.LotNumber,supplyLot.SupplyLotNum,SupplyCountStatus.Posting);
				}
			}
			SupplyCounts.SetStatus(supplyCountNum,SupplyCountStatus.Posting,SupplyCountStatus.Open,0,"");
		}

		private static string GetTextPosting(SupplyCount supplyCount) {
			return Lans.g("InventoryTracking","The stock count is being posted by")+" "+Userods.GetName(supplyCount?.UserNumClosed??0)+". "
				+Lans.g("InventoryTracking","If that post did not finish, the count can be resumed")+" "+MINUTES_POST_STALE+" "
				+Lans.g("InventoryTracking","minutes after it began.");
		}

		///<summary>Resumes the open count: returns it when it is Open. A count that is Posting longer than MINUTES_POST_STALE (a post that did not
		///finish) is opened again first (ReopenAfterFailedPost: the lines the post adjusted take their adjustment into their snapshot, the others keep
		///theirs), with an Inventory Adjust audit entry. Throws when the count is no longer open, or while its post may still be running.</summary>
		public static SupplyCount ResumeCount(long supplyCountNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<SupplyCount>(MethodBase.GetCurrentMethod(),supplyCountNum);
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT
				try {
					SupplySaves.ResumeCount(supplyCountNum);
				}
				catch(Api.ApiException ex) when(ex.Code=="count_posting") {
					throw new ApplicationException(GetTextPosting(SupplyReads.GetCountOpen(hasLines:false).Count),ex);
				}
				return SupplyReads.GetCountOpen(hasLines:false).Count;//the one that was resumed: there is one at a time
			}
			SupplyCount supplyCount=SupplyCounts.GetOne(supplyCountNum);
			if(supplyCount==null || !supplyCount.IsOpenOrPosting()) {
				throw new ApplicationException(Lans.g("InventoryTracking","The stock count was posted or discarded by another user."));
			}
			if(supplyCount.CountStatus==SupplyCountStatus.Open) {
				return supplyCount;
			}
			if(!SupplyCounts.IsPostingOlderThan(supplyCountNum,MINUTES_POST_STALE)) {
				throw new ApplicationException(GetTextPosting(supplyCount));
			}
			ReopenAfterFailedPost(supplyCountNum);
			RunAfterStockWritten(() => SecurityLogs.MakeLogEntry(EnumPermType.InventoryAdjust,0,"Stock count resumed after a post that did not finish (begun by "
				+Userods.GetName(supplyCount.UserNumClosed)+" on "+supplyCount.DateTimeClosed.ToShortDateString()+" "+supplyCount.DateTimeClosed.ToShortTimeString()
				+"): the lines it adjusted show no difference any more, the others keep the program's quantity of when they were counted "
				+"(supply count #"+supplyCountNum+")."));
			return SupplyCounts.GetOne(supplyCountNum);
		}

		///<summary>Discards the open count (Inventory Adjust, after a confirmation): closes it as Discarded in one UPDATE ... WHERE CountStatus=Open,
		///changes no stock, and writes an Inventory Adjust audit entry with who started it, when and how many lines it had. Its lines are kept with
		///it. Throws when it is no longer Open.</summary>
		public static void DiscardOpenCount(long supplyCountNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),supplyCountNum);
				return;
			}
			if(SupplyCalls.IsRouted()) {//MA-ROUTE-ACCT
				SupplySaves.DiscardCount(supplyCountNum);
				return;
			}
			SupplyCount supplyCount=SupplyCounts.GetOne(supplyCountNum);
			long countLines=SupplyCountLines.GetCountForCount(supplyCountNum);
			if(supplyCount==null
				|| !SupplyCounts.SetStatus(supplyCountNum,SupplyCountStatus.Open,SupplyCountStatus.Discarded,Security.CurUser?.UserNum??0,""))
			{
				throw new ApplicationException(Lans.g("InventoryTracking","The stock count was posted or discarded by another user, or is being posted."));
			}
			//The count is closed: the audit entry never makes this call report a failure (the window would offer to discard it again).
			RunAfterStockWritten(() => SecurityLogs.MakeLogEntry(EnumPermType.InventoryAdjust,0,"Stock count discarded: started by "+Userods.GetName(supplyCount.UserNum)
				+" on "+supplyCount.DateTimeEntry.ToShortDateString()+" "+supplyCount.DateTimeEntry.ToShortTimeString()+", "+countLines
				+" line(s) counted; stock not changed (supply count #"+supplyCountNum+")."));
		}
		#endregion Saved stock counts
	}

	///<summary>One material of one procedure: a supply, the lot (0 for stock without a lot, -1 for soonest-expiring first when it is deducted) and
	///a quantity.</summary>
	[Serializable]
	public class SupplyUsageLine {
		///<summary>FK to procedurelog.ProcNum.</summary>
		public long ProcNum;
		///<summary>FK to supply.SupplyNum.</summary>
		public long SupplyNum;
		///<summary>FK to supplylot.SupplyLotNum. 0: stock without a lot. -1: soonest-expiring first, chosen when it is deducted.</summary>
		public long SupplyLotNum;
		///<summary>Positive quantity used.</summary>
		public double Quantity;
		///<summary>MA-ROUTE-ACCT: of a lot typed from the package that is not stored yet (SupplyLotNum below -1, one for each): the OpenPMS API makes it with the
		///confirmation.</summary>
		public string LotNumber="";
		public DateTime DateExpiry;

		///<summary>For serialization.</summary>
		public SupplyUsageLine() {
		}

		public SupplyUsageLine(long procNum,long supplyNum,long supplyLotNum,double quantity) {
			ProcNum=procNum;
			SupplyNum=supplyNum;
			SupplyLotNum=supplyLotNum;
			Quantity=quantity;
		}

		public SupplyUsageLine Copy() {
			return (SupplyUsageLine)MemberwiseClone();
		}
	}

	///<summary>One receipt of an order item: quantity, and lot number and expiry date for supplies tracked by lot.</summary>
	[Serializable]
	public class SupplyReceiveLine {
		///<summary>FK to supplyorderitem.SupplyOrderItemNum.</summary>
		public long SupplyOrderItemNum;
		public double Quantity;
		///<summary>Blank for stock without a lot.</summary>
		public string LotNumber="";
		///<summary>MinValue when the lot has no expiry date.</summary>
		public DateTime DateExpiry;
	}
}
