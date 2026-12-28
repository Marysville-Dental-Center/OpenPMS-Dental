// READS-S2 (docs/port-notes/READS-S2.md): the schedule while its days are on the way from the OpenPMS API, and which rows belong to the days shown. The old picture stays for a moment and takes no click;
// then a text stands in its place (ScreenLoadNotice), so that nobody works in the appointments of another day.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental.UI {
	public partial class ControlApptPanel {
		private ScreenLoadNoticeKind _screenLoadNoticeKind=ScreenLoadNoticeKind.None;
		private string _textNotice="";
		///<summary>Of the picture that was drawn last: one of a day is not shown in the columns of a week.</summary>
		private bool _isPictureWeekly;

		///<summary>What is drawn is not of the days asked for: it takes no click and is not drawn anew.</summary>
		[Browsable(false)]
		public bool IsContentOld => _screenLoadNoticeKind!=ScreenLoadNoticeKind.None;

		///<summary>For what the user does with an appointment that is drawn. The Appointments module gives it from what it shows; without it the appointment is read.</summary>
		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public Func<long,Appointment?>? FuncGetAppointment { get; set; }

		///<summary>Around what this control saves by itself (a resize): the module's ApiSaveScope, so the answer brings the schedule. Null: none.</summary>
		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public Func<IDisposable?>? FuncBeginSaves { get; set; }

		private Appointment? GetAppointment(long aptNum) {
			return FuncGetAppointment==null ? Appointments.GetOneApt(aptNum) : FuncGetAppointment(aptNum);
		}

		///<summary>Of ScreenLoadNotice. None: everything is drawn from the tables as they are now.</summary>
		public void SetNotice(ScreenLoadNoticeKind screenLoadNoticeKind,string text) {
			_screenLoadNoticeKind=screenLoadNoticeKind;
			_textNotice=text;
			if(IsContentOld) {
				_isBubbleVisible=false;
				timerBubble.Enabled=false;
				panelHeaderTip.Visible=false;
				if(contrTempAppt!=null) {//a drag of the days before ends without a drop
					HideDraggableTempApptSingle();
				}
				_isLeftMouseDown=false;
				_isResizingAppt=false;
				BlockoutDragEnd();
				Cursor=Cursors.Default;
			}
			else {
				_isValidMain=false;
				_isValidHeaders=false;
				_isValidTimebars=false;
				RedrawAsNeeded();
			}
			Invalidate();
		}

		///<summary>At the end of OnPaint: over the picture, unless it is current or may stay for the moment.</summary>
		private void DrawNotice(Graphics g) {
			if(!IsContentOld || (_screenLoadNoticeKind==ScreenLoadNoticeKind.Waiting && _isPictureWeekly==IsWeeklyView)) {
				return;
			}
			g.Clear(UiTheme.Surface);//a rectangle would be smoothed at its edges, and the picture would show through there
			if(_textNotice=="") {
				return;
			}
			using Font font=new Font(UiTheme.FontBody.FontFamily,LayoutManager.Scale(UiTheme.FontBody.SizeInPoints));
			int pad=LayoutManager.Scale(24);
			Rectangle rectangle=new Rectangle(pad,pad,Math.Max(1,Width-2*pad),Math.Max(1,Height-2*pad));
			TextRenderer.DrawText(g,_textNotice,font,rectangle,UiTheme.Text,TextFormatFlags.HorizontalCenter|TextFormatFlags.Top|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
		}

		///<summary>Whether a row of TableAppointments is of these days. The appointments on the pinboard are in the table too, whatever their day: they are no part of a day's production, of the
		///providers' bars, or of the weekdays that have something.</summary>
		public static bool IsOnDays(DataRow dataRow,DateTime dateStart,DateTime dateEnd) {
			DateTime dateAppt=PIn.DateT(dataRow["AptDateTime"].ToString()).Date;
			return dateAppt>=dateStart.Date && dateAppt<=dateEnd.Date;
		}

		///<summary>The color of the insurance's carrier, as the appointment itself is drawn with it; empty for none. idxLine: of the lines of the column insurance, of which there are countLines:
		///the primary and the secondary insurance, or one of the two alone.</summary>
		public static Color GetInsuranceColor(DataRow dataRow,int countLines,int idxLine) {
			bool isSecondary=countLines>1 ? idxLine==1 : dataRow["insColor1"].ToString()=="";
			string argb=dataRow[isSecondary ? "insColor2" : "insColor1"].ToString()??"";
			if(argb=="") {
				return Color.Empty;
			}
			Color color=Color.FromArgb(PIn.Int(argb));
			return color.ToArgb()==Color.Black.ToArgb() ? Color.Empty : color;//black is what a carrier has without a color
		}
	}
}
