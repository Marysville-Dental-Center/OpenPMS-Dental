// READS-PAYMENTS (docs/port-notes/READS-PAYMENTS.md): Edit Adjustment read through the OpenPMS API, in one answer (getAdjustmentEdit, getNewAdjustmentEdit). With the area off, the database is read. What
// is typed is the user's: a change from elsewhere shows in the procedure's figures and in what can be done with the adjustment, and Save finds out what else was changed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using Adjustment=OpenPmsDentalBusiness.Adjustment;

namespace OpenPmsDental {
	public partial class FormAdjust {
		private ReadsNotice? _readsNotice;
		///<summary>Null: read from the database.</summary>
		private ApiScreen<AdjustmentQuestion,AdjustmentData>? _apiScreen;
		private AdjustmentData? _adjustmentData;
		private bool _isFilled;
		///<summary>The window is covered until the answer is there: it was opened, or another procedure was chosen.</summary>
		private bool _isAskedFor;

		///<summary>The version that the window was filled with, for its save. A later answer does not change it: somebody else's change is told at the save.</summary>
		private string _eTagShown="";

		///<summary>For a stored adjustment by its number; null when it no longer exists. Read through the OpenPMS API, the window finds that out itself and says it.</summary>
		public static FormAdjust? CreateFor(long adjNum) {
			Adjustment? adjustment=AdjustmentReads.IsOn() ? new Adjustment { AdjNum=adjNum } : Adjustments.GetOne(adjNum);
			return adjustment==null ? null : new FormAdjust(null,adjustment);
		}

		///<summary>False: not read this way.</summary>
		private bool Reads_Open() {
			if(!AdjustmentReads.IsOn()) {
				return false;
			}
			_readsNotice=new ReadsNotice(this,PanelClient,LayoutManager,Lan.g(this,"The adjustment cannot be shown now."));
			_apiScreen=new ApiScreen<AdjustmentQuestion,AdjustmentData>(new ApiScreenSurroundings { ActionInvoke=_readsNotice.Invoke },"Adjustment",(x,y) => new AdjustmentData(x,y),Reads_Draw,Reads_StateChanged);
			FormClosed+=(sender,e) => {
				_apiScreen.Dispose();
				_readsNotice.Dispose();
			};
			Reads_Ask(IsNew ? AdjustmentQuestion.OfNew(_adjustment.PatNum,_adjustment.ProcNum) : AdjustmentQuestion.OfStored(_adjustment.AdjNum));
			_apiScreen.WhenShown(Reads_Fill);
			return true;
		}

		private void Reads_Ask(AdjustmentQuestion adjustmentQuestion) {
			_isAskedFor=true;
			_readsNotice!.Hold();
			_apiScreen!.Ask(adjustmentQuestion);
		}

		private void Reads_StateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			if(IsDisposed || !_isAskedFor) {
				return;//what is shown stays, and it is asked for again by itself
			}
			if(screenLoadState==ScreenLoadState.Failed && exception is ApiException apiException && apiException.Status==404) {
				_isAskedFor=false;//said once, however often it is asked for until the window has closed
				string text=_apiScreen!.Question?.ProcNum>0 ? "The adjustment or its procedure does not exist any more." : "The adjustment does not exist any more.";
				_readsNotice!.Invoke(() => {
					if(!IsDisposed) {
						MsgBox.Show(this,text);
						DialogResult=System.Windows.Forms.DialogResult.Cancel;
						Close();
					}
				});
				return;
			}
			_readsNotice!.Tell(screenLoadState,exception);
			_isAskedFor=screenLoadState!=ScreenLoadState.Shown;
		}

		private void Reads_Fill() {
			if(IsDisposed || _isFilled || _apiScreen?.Shown==null) {
				return;
			}
			_adjustmentData=_apiScreen.Shown;
			if(_adjustmentData.Adjustment!=null) {
				LedgerCalls.TakeStored(_adjustment,_adjustmentData.Adjustment);//whoever opened the window has it from a list that can be older
				_adjustmentOld=_adjustment.Clone();
				_eTagShown=_adjustmentData.RowETag;
			}
			OpeningWindow.Fill(this,() => {
				_readsNotice!.Release();
				LoadAdjustment();
				_isFilled=true;
			},_readsNotice!.Hold);
		}

		private void Reads_Draw(AdjustmentData adjustmentData) {
			if(IsDisposed || !_isFilled) {
				return;
			}
			_adjustmentData=adjustmentData;
			if(_isAskedFor) {
				_readsNotice!.Release();
			}
			if(!IsNew) {
				FillAttached();
			}
			FillProcedure();
		}

		///<summary>False: they are asked for now, and FillProcedure is called again when they are there.</summary>
		private bool Reads_HasFigures() {
			if(_adjustmentData==null || _adjustment.ProcNum==0 || _adjustmentData.ProcNum==_adjustment.ProcNum) {
				return true;
			}
			Reads_Ask(IsNew ? AdjustmentQuestion.OfNew(_adjustment.PatNum,_adjustment.ProcNum) : AdjustmentQuestion.OfStored(_adjustment.AdjNum,_adjustment.ProcNum));
			return false;
		}

		///<summary>The server's time as the program has always asked for it, or, read through the API, the same from its answers without a call.</summary>
		private DateTime GetNow() {
			return _adjustmentData==null ? MiscData.GetNowDateTime() : PracticeClock.GetNow();
		}

		private bool IsGuarantorInCollections() {
			return _adjustmentData==null ? _program.Enabled && _patientGuar!=null && Patients.IsGuarCollections(_patientGuar.PatNum) : _adjustmentData.IsGuarantorInCollections;
		}

		private bool IsOnPayPlan() {
			return _adjustmentData==null ? PayPlanLinks.GetForFKeyAndLinkType(_adjustment.AdjNum,PayPlanLinkType.Adjustment).Count>0 : _adjustmentData.IsOnPayPlan;
		}

		///<summary>What is stored now; null when it does not exist any more, or cannot be read.</summary>
		private static Adjustment? GetStored(long adjNum) {
			if(!AdjustmentReads.IsOn()) {
				return Adjustments.GetOne(adjNum);
			}
			try {
				return AdjustmentReads.Read(adjNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("READS-PAYMENTS: adjustment "+adjNum+" not read: "+ex.ToLogLine());
				return null;
			}
		}
	}
}
