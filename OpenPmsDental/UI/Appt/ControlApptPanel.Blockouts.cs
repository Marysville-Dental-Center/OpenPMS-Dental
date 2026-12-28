// FB-2b-1 (docs/specs/fb2-blockouts-and-mounts.md, section 3): a blockout dragged to another time, operatory or day, resized from its bottom
// edge, or edited by a double-click on its label band (anywhere on one that blocks scheduling). The panel finds the blockout under the mouse,
// draws a half-transparent ghost where it will land and raises BlockoutDropped and BlockoutDoubleClicked with the facts only; ControlAppt
// checks and saves through BlockoutMove, as it does for appointments.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental.UI {
	public partial class ControlApptPanel {
		#region Fields - Private Blockout Drag
		///<summary>The blockout pressed with the left button outside any appointment, or null.</summary>
		private Schedule? _scheduleBlockoutGrabbed;
		///<summary>The operatory it was grabbed in.</summary>
		private long _opNumBlockoutGrabbed;
		///<summary>Grabbed by its bottom edge: the drag resizes it.</summary>
		private bool _isResizingBlockout;
		///<summary>The mouse moved 3 pixels or more since the press.</summary>
		private bool _isBlockoutDragged;
		///<summary>Where the drop would put it now: start (move) or stop (resize) before rounding, day and operatory.</summary>
		private DateTime _dateBlockoutDrop;
		private TimeSpan _timeBlockoutDrop;
		private long _opNumBlockoutDrop;
		///<summary>The blockout as the drop would save it, drawn as the ghost; null when the drop would be refused (only the outline shows).</summary>
		private Schedule? _scheduleBlockoutGhost;
		///<summary>The drop would be refused where the mouse is: the pointer says so, and the ghost is drawn hatched.</summary>
		private bool _isBlockoutDropRefused;
		#endregion Fields - Private Blockout Drag

		#region Events - Blockout
		///<summary>A blockout was dragged and dropped (moved or resized). ControlAppt checks and saves it.</summary>
		public event EventHandler<BlockoutDroppedEventArgs>? BlockoutDropped;
		///<summary>A double-click on a blockout's label band, or anywhere on one that blocks scheduling: Edit Blockout. DateT is the blockout's
		///date and start.</summary>
		public event EventHandler<ApptMainClickEventArgs>? BlockoutDoubleClicked;
		#endregion Events - Blockout

		#region Methods - Blockout Geometry
		///<summary>Where the blockout is drawn in the operatory, in main bitmap coordinates, or null when that operatory is not showing. The same
		///rectangle DrawBlockouts paints.</summary>
		private RectangleF? GetBlockoutRectMain(Schedule schedule,long opNum) {
			int idxOp=GetIndexOp(opNum,ListOpsVisible);
			if(idxOp==-1) {
				return null;
			}
			TimeSpan length=schedule.StopTime-schedule.StartTime;
			float y=schedule.StartTime.Hours*_heightLine*_rowsPerHr+schedule.StartTime.Minutes*_heightLine/_minPerRow;
			float height=length.Hours*_heightLine*_rowsPerHr+length.Minutes*_heightLine/_minPerRow;
			if(IsWeeklyView) {
				int dayofweek=_listDayOfWeeks.IndexOf(schedule.SchedDate.DayOfWeek);
				return new RectangleF(dayofweek*_widthWeekDay+_widthWeekAppt*idxOp,y,_widthWeekAppt-1,height);
			}
			return new RectangleF(_widthOpCol*idxOp+WidthProvOnAppt*2,y,_widthOpCol-1-WidthProvOnAppt*2,height);
		}

		///<summary>The blockout (not a Web Sched ASAP one) under the point, in coordinates of this control, with the operatory and the zone hit;
		///null when there is none. Appointments are tested first by the callers: an appointment on a blockout wins.</summary>
		private Schedule? HitTestBlockout(Point point,out long opNum,out BlockoutZone blockoutZone) {
			opNum=0;
			blockoutZone=BlockoutZone.None;
			if(ListSchedules==null || ListOpsVisible.Count==0 || ListDayOfWeeks.IsNullOrEmpty() || point.Y<_heightProvOpHeaders) {
				return null;
			}
			if(hScrollBar1.Visible && point.Y>=hScrollBar1.Location.Y) {
				return null;
			}
			PointF pointMain=TranslateContrToMain(point);
			List<Schedule> listSchedules=Schedules.GetListForType(ListSchedules,ScheduleType.Blockout,0);
			for(int i=listSchedules.Count-1;i>=0;i--) {//the last drawn is on top
				for(int o=0;o<listSchedules[i].Ops.Count;o++) {
					RectangleF? rectangle=GetBlockoutRectMain(listSchedules[i],listSchedules[i].Ops[o]);
					if(rectangle==null || !IsOpShown(listSchedules[i].Ops[o])) {
						continue;
					}
					BlockoutZone zone=BlockoutMove.GetZone(rectangle.Value,pointMain,_heightLine*RowsPerIncr,
						BlockoutMove.GetHeightBottomBand(rectangle.Value.Height,LayoutManager.ScaleF(1f)));
					if(zone!=BlockoutZone.None) {
						opNum=listSchedules[i].Ops[o];
						blockoutZone=zone;
						return listSchedules[i];
					}
				}
			}
			return null;
		}

		///<summary>The pointer over a blockout with no appointment under the mouse: the up-down arrows on its bottom edge, a hand where a
		///double-click edits it (the label band, or all of a blockout that blocks scheduling).</summary>
		private Cursor GetBlockoutCursor(Point point) {
			Schedule? schedule=HitTestBlockout(point,out long _,out BlockoutZone zone);
			if(schedule==null) {
				return Cursors.Default;
			}
			if(zone==BlockoutZone.Bottom) {
				return Cursors.SizeNS;
			}
			if(zone==BlockoutZone.Label || Schedules.IsAppointmentBlocking(schedule.BlockoutType)) {
				return Cursors.Hand;
			}
			return Cursors.Default;
		}
		#endregion Methods - Blockout Geometry

		#region Methods - Blockout Mouse
		///<summary>Mouse down with the left button outside any appointment: remembers the blockout under it, if any. Nothing else changes until
		///the mouse moves 3 pixels.</summary>
		private void BlockoutGrab(Point point) {
			BlockoutDragEnd();
			Schedule? schedule=HitTestBlockout(point,out long opNum,out BlockoutZone zone);
			if(schedule==null) {
				return;
			}
			_scheduleBlockoutGrabbed=schedule;
			_opNumBlockoutGrabbed=opNum;
			_isResizingBlockout=(zone==BlockoutZone.Bottom);
		}

		///<summary>Mouse move with the left button down on a grabbed blockout: once past 3 pixels, works out the drop and the ghost.</summary>
		private void BlockoutDragMove(Point point) {
			Schedule? schedule=_scheduleBlockoutGrabbed;
			if(schedule==null) {
				return;
			}
			if(!_isBlockoutDragged && Math.Abs(point.X-_pointMouseOrigin.X)<3 && Math.Abs(point.Y-_pointMouseOrigin.Y)<3) {
				return;//enhances double clicking, as for appointments
			}
			_isBlockoutDragged=true;
			TimeSpan? timeOrigin=YPosToTime(Math.Max(_pointMouseOrigin.Y,(int)_heightProvOpHeaders));
			TimeSpan? timeNow=YPosToTime(Math.Max(point.Y,(int)_heightProvOpHeaders));
			if(timeOrigin==null || timeNow==null) {
				return;
			}
			TimeSpan delta=timeNow.Value-timeOrigin.Value;
			BlockoutDragKind kind=_isResizingBlockout ? BlockoutDragKind.Resize : BlockoutDragKind.Move;
			if(kind==BlockoutDragKind.Resize) {
				_timeBlockoutDrop=schedule.StopTime+delta;
				_dateBlockoutDrop=schedule.SchedDate;
				_opNumBlockoutDrop=_opNumBlockoutGrabbed;
			}
			else {
				_timeBlockoutDrop=schedule.StartTime+delta;
				_dateBlockoutDrop=IsWeeklyView ? DateStart.AddDays(XPosToDay(point.X)) : schedule.SchedDate;
				_opNumBlockoutDrop=ListOpsVisible[XPosToOpIdx(point.X)].OperatoryNum;
			}
			BlockoutMovePlan plan=BlockoutMove.Plan(schedule,_opNumBlockoutGrabbed,_dateBlockoutDrop,_timeBlockoutDrop,_opNumBlockoutDrop,kind,MinPerIncr,
				x => Operatories.GetOperatory(x)?.ClinicNum??0);
			_scheduleBlockoutGhost=plan.IsUnchanged ? schedule : plan.ScheduleNew;
			_isBlockoutDropRefused=_scheduleBlockoutGhost==null || !IsOpShown(_opNumBlockoutDrop) || (!plan.IsUnchanged && IsOverlapRefused(_scheduleBlockoutGhost));
			if(_isBlockoutDropRefused) {
				Cursor=Cursors.No;//the drop would be refused here (an operatory it covers, another clinic, past midnight, another blockout)
			}
			else {
				Cursor=_isResizingBlockout ? Cursors.SizeNS : Cursors.SizeAll;
			}
			Invalidate();
		}

		///<summary>Whether the drop would overlap another blockout showing on the schedule in a shared operatory and be refused for it: unless
		///ReplaceExistingBlockout is on and the type blocks scheduling (then the module asks to replace them). Read from the schedules the panel
		///shows, without the database; the module checks the database again on the drop.</summary>
		private bool IsOverlapRefused(Schedule scheduleNew) {
			if(ListSchedules==null || !Schedules.Overlaps(scheduleNew,ListSchedules)) {
				return false;
			}
			return !PrefC.GetBool(PrefName.ReplaceExistingBlockout) || !Schedules.IsAppointmentBlocking(scheduleNew.BlockoutType);
		}

		///<summary>Mouse up on a grabbed and dragged blockout: raises BlockoutDropped with where it was dropped. A press without a drag stays a click.</summary>
		private void BlockoutDrop() {
			Schedule? schedule=_scheduleBlockoutGrabbed;
			if(schedule==null || !_isBlockoutDragged) {
				return;
			}
			BlockoutDroppedEventArgs args=new BlockoutDroppedEventArgs(schedule,_opNumBlockoutGrabbed,_dateBlockoutDrop,_timeBlockoutDrop,
				_opNumBlockoutDrop,_isResizingBlockout ? BlockoutDragKind.Resize : BlockoutDragKind.Move);
			BlockoutDragEnd();//the ghost goes before any message the module shows
			BlockoutDropped?.Invoke(this,args);
		}

		///<summary>Forgets the grabbed blockout and its ghost.</summary>
		private void BlockoutDragEnd() {
			bool wasDragged=_isBlockoutDragged;
			_scheduleBlockoutGrabbed=null;
			_scheduleBlockoutGhost=null;
			_isBlockoutDropRefused=false;
			_isBlockoutDragged=false;
			_isResizingBlockout=false;
			if(wasDragged) {
				Cursor=Cursors.Default;
				Invalidate();
			}
		}

		///<summary>The double-click outside any appointment: on a blockout's label band, or anywhere on one that blocks scheduling, raises
		///BlockoutDoubleClicked and returns true. Elsewhere on a blockout it returns false, and the double-click books as before.</summary>
		private bool TryBlockoutDoubleClick() {
			Schedule? schedule=HitTestBlockout(_pointMouseOrigin,out long opNum,out BlockoutZone zone);
			if(schedule==null) {
				return false;
			}
			if(zone!=BlockoutZone.Label && !Schedules.IsAppointmentBlocking(schedule.BlockoutType)) {
				return false;
			}
			BlockoutDoubleClicked?.Invoke(this,new ApptMainClickEventArgs { DateT=schedule.SchedDate.Date+schedule.StartTime,OpNum=opNum,
				Location=_pointMouseOrigin });
			return true;
		}
		#endregion Methods - Blockout Mouse

		#region Methods - Blockout Ghost
		///<summary>While a blockout is dragged: its outline where it is, and a half-transparent copy where it will land, with its type and new
		///times, in each operatory showing. Drawn over the schedule, clipped to the main area.</summary>
		private void DrawBlockoutGhost(Graphics graphics) {
			Schedule? schedule=_scheduleBlockoutGrabbed;
			if(schedule==null || !_isBlockoutDragged) {
				return;
			}
			GraphicsState graphicsState=graphics.Save();
			try {
				graphics.SetClip(new RectangleF(TranslateXMainToContr(hScrollBar1.Value),_heightProvOpHeaders,_widthMainVisible,_heightMainVisible));
				Color colorType=Defs.GetColor(DefCat.BlockoutTypes,schedule.BlockoutType);
				using Pen penOutline=new Pen(ControlPaint.Dark(colorType),LayoutManager.ScaleF(2f)) { DashStyle=DashStyle.Dash };
				for(int o=0;o<schedule.Ops.Count;o++) {
					RectangleF? rectangle=GetBlockoutRectMain(schedule,schedule.Ops[o]);
					if(rectangle!=null && IsDayShowing(schedule.SchedDate)) {
						RectangleF rectangleContr=ToContr(rectangle.Value);
						graphics.DrawRectangle(penOutline,rectangleContr.X,rectangleContr.Y,rectangleContr.Width,rectangleContr.Height);
					}
				}
				Schedule? scheduleGhost=_scheduleBlockoutGhost;
				if(scheduleGhost==null) {
					return;//the drop would be refused here
				}
				using Brush brushGhost=_isBlockoutDropRefused
					? (Brush)new HatchBrush(HatchStyle.WideDownwardDiagonal,UiTheme.Translucent(ControlPaint.DarkDark(colorType),70),UiTheme.Translucent(colorType,110))
					: new SolidBrush(UiTheme.Translucent(colorType,150));
				using Pen penGhost=new Pen(ControlPaint.DarkDark(colorType),LayoutManager.ScaleF(1f));
				using SolidBrush brushLabel=new SolidBrush(UiTheme.Translucent(colorType,235));
				string text=Defs.GetName(DefCat.BlockoutTypes,scheduleGhost.BlockoutType)+"\r\n"
					+(DateTime.MinValue+scheduleGhost.StartTime).ToShortTimeString()+" - "+(DateTime.MinValue+scheduleGhost.StopTime).ToShortTimeString();
				for(int o=0;o<scheduleGhost.Ops.Count;o++) {
					RectangleF? rectangle=GetBlockoutRectMain(scheduleGhost,scheduleGhost.Ops[o]);
					if(rectangle==null || !IsDayShowing(scheduleGhost.SchedDate)) {
						continue;
					}
					RectangleF rectangleContr=ToContr(rectangle.Value);
					graphics.FillRectangle(brushGhost,rectangleContr);
					graphics.DrawRectangle(penGhost,rectangleContr.X,rectangleContr.Y,rectangleContr.Width,rectangleContr.Height);
					//The label on an almost solid background: on a resize the ghost starts where the blockout's own label is drawn.
					SizeF sizeText=graphics.MeasureString(text,_font,(int)Math.Max(1,rectangleContr.Width));
					graphics.FillRectangle(brushLabel,rectangleContr.X+1,rectangleContr.Y+1,Math.Min(rectangleContr.Width-2,sizeText.Width+2),
						Math.Min(rectangleContr.Height-2,sizeText.Height));
					graphics.DrawString(text,_font,_brushBlockText,rectangleContr);
				}
			}
			finally {
				graphics.Restore(graphicsState);
			}
		}

		private RectangleF ToContr(RectangleF rectangleMain) {
			return new RectangleF(TranslateXMainToContr(rectangleMain.X),TranslateYMainToContr(rectangleMain.Y),rectangleMain.Width,rectangleMain.Height);
		}

		///<summary>Day view shows only the selected day; week view the days of its week.</summary>
		private bool IsDayShowing(DateTime date) {
			if(!IsWeeklyView) {
				return date.Date==DateSelected.Date;
			}
			return date.Date>=DateStart.Date && date.Date<DateStart.Date.AddDays(7) && _listDayOfWeeks.Contains(date.DayOfWeek);
		}
		#endregion Methods - Blockout Ghost
	}

	///<summary>A blockout dragged and dropped on the schedule: what the panel drew and where it was dropped (FB-2b-1).</summary>
	public class BlockoutDroppedEventArgs:EventArgs {
		///<summary>The blockout as the schedule drew it.</summary>
		public Schedule ScheduleDrawn { get; }
		public long OpNumGrabbed { get; }
		///<summary>The day it was dropped on (week view; the same day in day view and for a resize).</summary>
		public DateTime DateNew { get; }
		///<summary>The new start (move) or stop (resize), not yet rounded to the increment.</summary>
		public TimeSpan TimeNew { get; }
		public long OpNumNew { get; }
		public BlockoutDragKind Kind { get; }

		public BlockoutDroppedEventArgs(Schedule scheduleDrawn,long opNumGrabbed,DateTime dateNew,TimeSpan timeNew,long opNumNew,BlockoutDragKind kind) {
			ScheduleDrawn=scheduleDrawn;
			OpNumGrabbed=opNumGrabbed;
			DateNew=dateNew;
			TimeNew=timeNew;
			OpNumNew=opNumNew;
			Kind=kind;
		}
	}
}
