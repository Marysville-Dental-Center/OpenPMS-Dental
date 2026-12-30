// READS-S2 (docs/port-notes/READS-S2.md): the schedule while its days are on the way from the OpenPMS API, and which rows belong to the days shown. The old picture stays for a moment and takes no click;
// then a text stands in its place (ScreenLoadNotice), so that nobody works in the appointments of another day.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental.UI {
	public partial class ControlApptPanel {
		private ScreenLoadNoticeKind _screenLoadNoticeKind=ScreenLoadNoticeKind.None;
		private string _textNotice="";
		///<summary>Of the picture that was drawn last: one of a day is not shown in the columns of a week.</summary>
		private bool _isPictureWeekly;

		private static bool IsReadThroughApi => OpenPmsDentalBusiness.Api.ApiRouting.IsReadInThisBuild(OpenPmsDentalBusiness.Api.ApiArea.Appointments);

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

		///<summary>The number of the patient's picture for an appointment that is drawn, 0 for none. The Appointments module gives it from what it shows; without it the picture is looked for in the database.</summary>
		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public Func<long,long>? FuncGetPictureDocNum { get; set; }

		///<summary>The blockouts that are drawn of that day in that operatory (0: in any), for the checks before something is saved, which the API makes again. They are read while the schedule is
		///read from the database.</summary>
		private List<Schedule> GetBlockoutsShown(DateTime dateTime,long opNum) {
			if(!IsReadThroughApi) {
				return Schedules.GetAllForDateAndType(dateTime,ScheduleType.Blockout,listOpNums:new List<long> { opNum });
			}
			return ListSchedules.FindAll(x => x.SchedType==ScheduleType.Blockout && x.SchedDate.Date==dateTime.Date && (opNum==0 || x.Ops.Contains(opNum)));
		}

		#region The picture in the bubble
		private long _docNumBubble;
		private Bitmap? _bitmapBubblePicture;

		///<summary>It comes in the background, and the bubble is drawn again with it. Null: none, or not here yet. The caller disposes it.</summary>
		private Bitmap? GetBubblePicture(long aptNum,long patNum) {
			long docNum=FuncGetPictureDocNum?.Invoke(aptNum)??0;
			if(docNum==_docNumBubble) {
				return _bitmapBubblePicture==null ? null : new Bitmap(_bitmapBubblePicture);
			}
			_docNumBubble=docNum;
			_bitmapBubblePicture?.Dispose();
			_bitmapBubblePicture=null;
			if(docNum==0) {
				return null;
			}
			System.Threading.Tasks.Task.Run(() => {
				Bitmap bitmap=ImageFiles.GetSmallPicture(docNum,0,patNum,"","","");//"not available" when there is none
				try {
					BeginInvoke(() => ShowBubblePicture(docNum,bitmap));
				}
				catch(InvalidOperationException) {//closed meanwhile
					bitmap.Dispose();
				}
			});
			return null;
		}

		private void ShowBubblePicture(long docNum,Bitmap bitmap) {
			if(IsDisposed || docNum!=_docNumBubble) {
				bitmap.Dispose();
				return;
			}
			_bitmapBubblePicture=bitmap;
			int idxAppt=HitTestApptOrMirror(_pointBubbleTimer,out bool isMirror);
			if(idxAppt==-1 || idxAppt!=_bubbleApptIdx) {
				return;
			}
			bool isVisible=_isBubbleVisible;
			_bubbleApptIdx=-1;//or it only moves
			BubbleDraw(_pointBubbleTimer,idxAppt,isMirror);
			_isBubbleVisible|=isVisible && _bubbleApptIdx==idxAppt;
		}
		#endregion The picture in the bubble

		private Appointment? GetAppointment(long aptNum) {
			return FuncGetAppointment==null ? Appointments.GetOneApt(aptNum) : FuncGetAppointment(aptNum);
		}

		///<summary>Of ScreenLoadNotice. None: everything is drawn from the tables as they are now.</summary>
		public void SetNotice(ScreenLoadNoticeKind screenLoadNoticeKind,string text) {
			_screenLoadNoticeKind=screenLoadNoticeKind;
			_textNotice=text;
			//The scroll bars are windows of their own: they would stand over the text, before the first day even in the middle of it.
			bool isTextInPlace=IsContentOld && screenLoadNoticeKind!=ScreenLoadNoticeKind.Waiting;
			vScrollBar1.Visible=!isTextInPlace;
			hScrollBar1.Visible=!isTextInPlace;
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
			ScreenNoticePanel.Draw(g,Size,_textNotice,LayoutManager);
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
