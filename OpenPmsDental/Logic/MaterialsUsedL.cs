// Inventory tracking (docs/specs/inventory-tracking.md): opens the Materials used panel by itself after procedures are completed, from every
// completion path of the program, one panel per user action. CH-AUTO-3: then the attachment prompt (ProcedureAttachmentsPromptL), inventory
// tracking on or off.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SuppliesArea;

namespace OpenPmsDental {
	///<summary>The business layer raises InventoryTracking.ProcSetComplete for every procedure completed in this program (Procedures.Insert and
	///Procedures.Update, also through the Middle Tier). This class collects the ones completed on the main thread, by the user's own action, and
	///when the program is idle again and the window the user worked in is active again (any message box or window the same action opened has
	///closed), opens one Materials used panel for the procedures of that action that await materials. So no completion path has to call it: the
	///Chart module, the procedure edit window, the appointment windows, broken appointments and the Account module all reach it. Procedures
	///completed on another thread are left on the Awaiting Materials list. CH-AUTO-3: it collects InventoryTracking.ProcCompleted, raised also
	///while tracking is off (the panel then opens for none), and after the panel asks the procedures' provider for their claim attachments
	///(ProcedureAttachmentsPromptL.Prompt); procedures completed on another thread are left to the work list.</summary>
	public static class MaterialsUsedL {
		private static readonly List<long> _listProcNumsQueued=new List<long>();
		///<summary>The window that was active when the first procedure of the action was completed.</summary>
		private static Form _formOrigin;
		private static Control _controlMainThread;
		private static bool _isShowing;
		private static bool _isStarted;

		///<summary>Called once by the main window. controlMainThread tells the main thread from the others.</summary>
		public static void Start(Control controlMainThread) {
			if(_isStarted) {
				return;
			}
			_isStarted=true;
			_controlMainThread=controlMainThread;
			InventoryTracking.ProcCompleted+=InventoryTracking_ProcSetComplete;
			Application.Idle+=Application_Idle;
		}

		private static void InventoryTracking_ProcSetComplete(long procNum) {
			if(_controlMainThread==null || _controlMainThread.IsDisposed || _controlMainThread.InvokeRequired) {
				return;//Not the user's action on the main thread: the procedure stays on the Awaiting Materials list.
			}
			if(!_listProcNumsQueued.Contains(procNum)) {
				_listProcNumsQueued.Add(procNum);
			}
			if(_formOrigin==null) {
				_formOrigin=Form.ActiveForm;
			}
		}

		private static void Application_Idle(object sender,EventArgs e) {
			if(_listProcNumsQueued.Count==0 || _isShowing) {
				return;
			}
			Form formActive=Form.ActiveForm;
			if(formActive==null) {
				return;//Another program is in front, or a message box of the action is still open. Wait.
			}
			if(_formOrigin!=null && !_formOrigin.IsDisposed && _formOrigin.Visible && formActive!=_formOrigin) {
				return;//A window the action opened is still open.
			}
			List<long> listProcNums=_listProcNumsQueued.ToList();
			_listProcNumsQueued.Clear();
			_formOrigin=null;
			_isShowing=true;
			try {
				ShowForAwaiting(formActive,listProcNums);
			}
			catch(Exception ex) {
				MessageBox.Show(formActive,Lan.g("FormMaterialsUsed","The Materials used window could not open. The procedures are on the Awaiting Materials list.")
					+"\r\n"+ex.Message);
			}
			finally {
				_isShowing=false;
			}
			ProcedureAttachmentsPromptL.Prompt(formActive,listProcNums);//CH-AUTO-3: reads in the background, never blocks; opens only when needed
		}

		///<summary>Opens the Materials used panel for those of the procedures that await materials, filled with their codes' default materials. Does
		///nothing when tracking is off or none awaits materials. Returns true when the user confirmed.</summary>
		public static bool ShowForAwaiting(IWin32Window owner,List<long> listProcNums) {
			if(!InventoryTracking.IsEnabled() || listProcNums.Count==0) {
				return false;
			}
			SupplyMaterialsToShow supplyMaterialsToShow=SupplyReads.GetMaterials(listProcNums);
			if(supplyMaterialsToShow.ListProcNumsAwaiting.Count==0) {
				return false;
			}
			using FormMaterialsUsed formMaterialsUsed=new FormMaterialsUsed();
			formMaterialsUsed.ListProcNums=listProcNums.FindAll(x => supplyMaterialsToShow.ListProcNumsAwaiting.Contains(x));
			formMaterialsUsed.MaterialsLoaded=supplyMaterialsToShow;
			return formMaterialsUsed.ShowDialog(owner)==DialogResult.OK;
		}

		///<summary>The procedure edit window's Materials button: the materials of one complete procedure, what it holds now or, while it awaits
		///materials, its code's defaults. Changing materials that were already confirmed needs Completed Procedure Edit Misc for the procedure's date.
		///While tracking is off, the materials a procedure recorded (an implant's lot) can still be seen, read-only.</summary>
		public static void ShowForProcedure(IWin32Window owner,long procNum) {
			SupplyMaterialsToShow supplyMaterialsToShow=SupplyReads.GetMaterials(new List<long> { procNum });
			Procedure procedure=supplyMaterialsToShow.ListProcedures.FirstOrDefault();
			bool isEnabled=InventoryTracking.IsEnabled();
			if(procedure==null || (isEnabled && procedure.ProcStatus!=ProcStat.C)) {
				MsgBox.Show("FormMaterialsUsed","Materials are recorded for complete procedures. Set the procedure complete and save it first.");
				return;
			}
			bool isAwaiting=supplyMaterialsToShow.ListProcNumsAwaiting.Count>0;
			using FormMaterialsUsed formMaterialsUsed=new FormMaterialsUsed();
			formMaterialsUsed.MaterialsLoaded=supplyMaterialsToShow;
			formMaterialsUsed.ListProcNums=new List<long> { procNum };
			formMaterialsUsed.IsReadOnly=!isEnabled || procedure.ProcStatus!=ProcStat.C
				|| (!isAwaiting && !Security.IsAuthorized(EnumPermType.ProcCompleteEditMisc,procedure.ProcDate,suppressMessage:true));
			formMaterialsUsed.ShowDialog(owner);
		}

		///<summary>The text for the procedure edit window: the lots of the implants the procedure holds, like "Implant lot: A123, B456". Blank when it
		///holds no implant with a lot.</summary>
		public static string GetImplantLotText(SupplyMaterialsToShow supplyMaterialsToShow) {
			List<string> listLotNumbers=supplyMaterialsToShow.ListHeld
				.FindAll(x => x.SupplyLotNum>0 && supplyMaterialsToShow.ListSettings.Any(y => y.SupplyNum==x.SupplyNum && y.IsImplant))
				.Select(x => supplyMaterialsToShow.ListLots.Find(y => y.SupplyLotNum==x.SupplyLotNum)?.LotNumber).Where(x => x!=null).Distinct().ToList();
			return GetImplantLotText(listLotNumbers);
		}

		///<summary>The same, read for the procedure. Blank also when the database has no inventory tables.</summary>
		public static string GetImplantLotText(long procNum) {
			return procNum==0 || !InventoryTracking.IsInstalled() ? "" : GetImplantLotText(SupplyReads.GetMaterials(new List<long> { procNum }));
		}

		///<summary>For the numbers of the lots; blank without any.</summary>
		public static string GetImplantLotText(IReadOnlyList<string> listLotNumbers) {
			return listLotNumbers.Count==0 ? "" : Lan.g("FormMaterialsUsed","Implant lot")+": "+string.Join(", ",listLotNumbers);
		}

		///<summary>Quantities above this are refused in the quantity cells of the inventory windows (Materials used, Receive, Stock Count): a barcode
		///scanned into a quantity cell instead of the Scan box looks like that (a UPC has 12 digits).</summary>
		public const double QTY_MAX=9999;
		///<summary>Materials used asks before a quantity above this.</summary>
		public const double QTY_ASK_MATERIALS=99;
		///<summary>Receive and Stock Count ask before a quantity above this.</summary>
		public const double QTY_ASK_STOCK=999;

		public enum QtyCheck {
			Ok,
			Ask,
			Refused,
		}

		///<summary>Refused above QTY_MAX, Ask above qtyAsk, otherwise Ok.</summary>
		public static QtyCheck CheckQty(double qty,double qtyAsk) {
			if(qty>QTY_MAX) {
				return QtyCheck.Refused;
			}
			if(qty>qtyAsk) {
				return QtyCheck.Ask;
			}
			return QtyCheck.Ok;
		}

		///<summary>For the quantity cells of the inventory windows: true when the typed quantity may be used. Above QTY_MAX it is refused with a
		///message; above qtyAsk the user is asked first.</summary>
		public static bool IsQtyAccepted(IWin32Window owner,double qty,double qtyAsk) {
			switch(CheckQty(qty,qtyAsk)) {
				case QtyCheck.Refused:
					MessageBox.Show(owner,Lan.g("FormMaterialsUsed","Quantities above")+" "+InventoryTracking.FormatQty(QTY_MAX)+" "
						+Lan.g("FormMaterialsUsed","are not accepted. A barcode scanned into a quantity cell looks like this; scan into the Scan box instead.")
						+"\r\n"+InventoryTracking.FormatQty(qty));
					return false;
				case QtyCheck.Ask:
					return MessageBox.Show(owner,Lan.g("FormMaterialsUsed","This is a large quantity. Use it?")+" "+InventoryTracking.FormatQty(qty),"",
						MessageBoxButtons.OKCancel)==DialogResult.OK;
			}
			return true;
		}
	}
}
