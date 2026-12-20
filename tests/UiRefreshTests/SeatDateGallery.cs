// The gallery of SEAT-DATE-2 (docs/specs/seat-date-claims.md, sections 2 and 3; docs/port-notes/SEAT-DATE.md): Edit Claim's strip for a claim
// waiting for its seat (state seat-waiting), the released line dated on the seat (seat-released) or sent on the preparation date (seat-prepdate),
// and Claims to Send's Waiting for Seat (OpenPmsDental.FormClaimsHeld#seat), as FitGallery draws them. FitGallery runs no Load and has no database,
// so the hold is made here as the OpenPMS API would give it and shown through the windows' own methods, by name (Seat_Apply, FillInfo,
// FillSeatGrid), the texts by ClaimsSeatDate. OPMS_SEATDATE_BEFORE=1 leaves the windows as main shows them (no strip; Claims to Send on Held) for
// the before pictures. Fictional names and numbers only (the program's own no-fee codes); no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of the seat-date parts (FitGallery, after its sample content).</summary>
	public static class SeatDateGallery {
		public const string WINDOW_CLAIM="OpenPmsDental.FormClaimEdit";
		public const string WINDOW_HELD="OpenPmsDental.FormClaimsHeld";
		///<summary>"1": the before pictures, the windows as main shows them.</summary>
		public const string VARIABLE_BEFORE="OPMS_SEATDATE_BEFORE";
		private const string STATE_PREFIX="seat";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static void Prepare(Control root,string window,string state) {
			if(!state.StartsWith(STATE_PREFIX,StringComparison.Ordinal)) {
				return;
			}
			Form? form=root as Form ?? root.FindForm();
			if(form==null) {
				return;
			}
			bool isBefore=Environment.GetEnvironmentVariable(VARIABLE_BEFORE)=="1";
			if(window==WINDOW_CLAIM) {
				PrepareClaim(form,state.Substring(STATE_PREFIX.Length).TrimStart('-'),isBefore);
			}
			else if(window==WINDOW_HELD) {
				PrepareHeld(form,isBefore);
			}
		}

		private static object Get(Form form,string name) {
			return form.GetType().GetField(name,FLAGS)?.GetValue(form) ?? throw new MissingFieldException(form.GetType().Name,name);
		}

		///<summary>A procedure without its constructor (it reads a preference; no database here).</summary>
		private static Procedure Proc(long procNum,string toothNum) {
			Procedure procedure=(Procedure)RuntimeHelpers.GetUninitializedObject(typeof(Procedure));
			procedure.ProcNum=procNum;
			procedure.ToothNum=toothNum;
			procedure.ToothRange="";
			return procedure;
		}

		private static List<Procedure> Bridge() {
			return new List<Procedure> { Proc(41,"4"),Proc(42,"5"),Proc(43,"6") };
		}

		private static ClaimSeatHold Hold(string state) {
			return new ClaimSeatHold { HoldNum=5,State=state,Group="Bridges",PrepDate=new DateOnly(2026,12,1),ProcNums=new List<long> { 41,42,43 },
				SeatCodes=new List<string> { "N4118","N4119" } };
		}

		///<summary>The state's hold on a claim of a three-unit bridge, its status Unsent while it waits.</summary>
		private static void PrepareClaim(Form form,string state,bool isBefore) {
			OpenPmsDental.UI.ComboBox comboClaimStatus=(OpenPmsDental.UI.ComboBox)Get(form,"comboClaimStatus");
			comboClaimStatus.Items.Clear();
			comboClaimStatus.Items.Add("Unsent");
			comboClaimStatus.Items.Add("Waiting to Send");
			comboClaimStatus.Items.Add("Sent");
			comboClaimStatus.SelectedIndex=state=="waiting" ? 0 : 2;
			((Control)Get(form,"textDateService")).Text="12/01/2026";
			((Control)Get(form,"textDateSent")).Text=state=="waiting" ? "" : "12/22/2026";
			MethodInfo? methodInfo=form.GetType().GetMethod("Seat_Apply",FLAGS);
			if(isBefore || methodInfo==null) {
				return;//main: no strip
			}
			ClaimSeatHold claimSeatHold=Hold(state=="waiting" ? ApiClaims.SeatHoldWaiting : ApiClaims.SeatHoldReleased);
			if(state=="released") {
				claimSeatHold.Released=new List<ClaimSeatHoldReleasedItem> { new ClaimSeatHoldReleasedItem { On=ApiClaims.ReleaseOnSeat,
					ProcNums=claimSeatHold.ProcNums,SeatProcNum=55,SeatDate=new DateOnly(2026,12,22),ClaimNums=new List<long> { 82 },
					DateTimeReleased=new DateTimeOffset(2026,12,22,15,0,0,TimeSpan.Zero) } };
			}
			else if(state=="prepdate") {
				claimSeatHold.Released=new List<ClaimSeatHoldReleasedItem> { new ClaimSeatHoldReleasedItem { On=ApiClaims.ReleaseOnPrepDate,
					ProcNums=claimSeatHold.ProcNums,ClaimNums=new List<long> { 82 },UserNum=4,
					DateTimeReleased=new DateTimeOffset(2026,12,15,15,0,0,TimeSpan.Zero) } };
			}
			SeatHoldStrip seatHoldStrip=ClaimsSeatDate.GetStrip(claimSeatHold,82,null,Bridge(),ToothNumberingNomenclature.Universal,x => "Example User",x => x);
			methodInfo.Invoke(form,new object[] { seatHoldStrip,true });
			//The strip is added after FitGallery's font pass (which scales each control's font as Windows does at the gallery's scale): its lines and
			//buttons take the scaled font of the Save button, as the window's font is at that scale in the program (as ClaimLockGallery).
			Control butSave=(Control)Get(form,"butSave");
			foreach(string name in new[] { "_labelSeatLine1","_labelSeatLine2","_butSeatKeepWaiting","_butSeatPrepDate","_butSeatDateOnSeat" }) {
				((Control)Get(form,name)).Font=butSave.Font;
			}
		}

		///<summary>Claims to Send's Waiting for Seat with three fictional holds: no seat booked, a seat booked, a seat missed. Before: the Held view.</summary>
		private static void PrepareHeld(Form form,bool isBefore) {
			OpenPmsDental.UI.ComboBox comboShow=(OpenPmsDental.UI.ComboBox)Get(form,"comboShow");
			comboShow.Items.Clear();
			comboShow.Items.Add("Held");
			comboShow.Items.Add("To mail");
			comboShow.Items.Add("Failed");
			bool hasView=form.GetType().GetMethod("FillSeatGrid",FLAGS)!=null;
			if(!isBefore && hasView) {
				comboShow.Items.Add("Waiting for Seat");
			}
			comboShow.SelectedIndex=isBefore || !hasView ? 0 : 3;
			//The box's text at the body font at the scale, as LayoutManager scales it on a 150% screen (as HeldClaimsGallery).
			string textScale=Environment.GetEnvironmentVariable(FitGallery.VARIABLE_SCALE)??"";
			if(textScale.Trim()!="") {
				float scale=float.Parse(textScale.Trim(),CultureInfo.InvariantCulture);
				comboShow.Font=new Font(UiTheme.FontBody.FontFamily,UiTheme.FontBody.Size*scale,UiTheme.FontBody.Style);
			}
			form.GetType().GetMethod("FillInfo",FLAGS)!.Invoke(form,null);
			if(isBefore || !hasView) {
				return;
			}
			ClaimSeatHold claimSeatHoldBooked=Hold(ApiClaims.SeatHoldWaiting);
			claimSeatHoldBooked.HoldNum=6;
			claimSeatHoldBooked.Group="Crowns";
			claimSeatHoldBooked.ProcNums=new List<long> { 44 };
			claimSeatHoldBooked.PrepDate=new DateOnly(2026,12,8);
			claimSeatHoldBooked.WaitFrom=new DateOnly(2026,12,15);
			claimSeatHoldBooked.SeatBooked=new ClaimSeatHoldSeatBooked { AptNum=9,AptDateTime=new DateTimeOffset(new DateTime(2026,12,22,10,0,0,DateTimeKind.Local)) };
			ClaimSeatHold claimSeatHoldMissed=Hold(ApiClaims.SeatHoldWaiting);
			claimSeatHoldMissed.HoldNum=7;
			claimSeatHoldMissed.Group="Dentures";
			claimSeatHoldMissed.ProcNums=new List<long> { 45 };
			claimSeatHoldMissed.PrepDate=new DateOnly(2026,11,20);
			claimSeatHoldMissed.SeatBooked=new ClaimSeatHoldSeatBooked { AptNum=10,AptDateTime=new DateTimeOffset(new DateTime(2026,12,18,9,0,0,DateTimeKind.Local)) };
			List<ClaimSeatHoldListItem> listItems=new List<ClaimSeatHoldListItem> {
				new ClaimSeatHoldListItem { ClaimNum=1082,PatNum=2041,Hold=Hold(ApiClaims.SeatHoldWaiting),Alert=ApiClaims.SeatAlertNotBooked },
				new ClaimSeatHoldListItem { ClaimNum=1084,PatNum=2042,Hold=claimSeatHoldBooked },
				new ClaimSeatHoldListItem { ClaimNum=1086,PatNum=2043,Hold=claimSeatHoldMissed,Alert=ApiClaims.SeatAlertSeatMissed } };
			Dictionary<long,string> dictNames=new Dictionary<long,string> { [2041]="Sampleton, Alex",[2042]="Example, Jordan",[2043]="Sample, Riley" };
			List<Procedure> listProcedures=Bridge();
			listProcedures.Add(Proc(44,"14"));
			listProcedures.Add(Proc(45,""));
			List<SeatHoldRow> listRows=ClaimsSeatDate.GetRows(listItems,x => dictNames,x => listProcedures,new DateTime(2026,12,20),
				ToothNumberingNomenclature.Universal,x => x);
			form.GetType().GetMethod("FillSeatGrid",FLAGS)!.Invoke(form,new object[] { listRows });
		}
	}
}
