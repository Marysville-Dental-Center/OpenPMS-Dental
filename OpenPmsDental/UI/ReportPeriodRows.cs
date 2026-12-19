// RPT-PERIOD (docs/specs/report-periods.md): puts the period row (ControlReportPeriod) into a report window that Open Dental's designer laid
// out, in code, between InitializeComponent and InitializeLayoutManager, so the designer file is unchanged and the layout manager scales the
// row with the rest: above a window's two calendars, below its From and To (boxes, Windows' date pickers or Open Dental's date range picker),
// or in place of its month buttons ([<] [This] [>]). Where the row has no free place, everything under it moves down by the row and the
// window grows (a window never shrinks). Then it binds the row to the window's own From and To. Stateless.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental.UI {
	///<summary>A window that hands its report period to the reports it opens (Reports > Standard, RPT-PERIOD part 2).</summary>
	public interface IReportPeriodSource {
		///<summary>False when the window's From and To are not valid dates.</summary>
		bool TryGetReportRange(out DateTime dateFrom,out DateTime dateTo);
	}

	public static class ReportPeriodRows {
		///<summary>The row above the window's two calendars (From and To), as the mocks show it.</summary>
		public static ControlReportPeriod AddAboveCalendars(Form form,MonthCalendarOD monthCalendarFrom,MonthCalendarOD monthCalendarTo) {
			ControlReportPeriod controlReportPeriod=new ControlReportPeriod { Name="controlReportPeriod" };
			Rectangle rectangleBlock=Rectangle.Union(monthCalendarFrom.Bounds,monthCalendarTo.Bounds);
			Insert(form,monthCalendarFrom.Parent!,controlReportPeriod,rectangleBlock,isAbove:true);
			Bind(controlReportPeriod,monthCalendarFrom,monthCalendarTo);
			return controlReportPeriod;
		}

		///<summary>The row under the window's From and To: date boxes (ValidDate) or Windows' date pickers.</summary>
		public static ControlReportPeriod AddBelowDates(Form form,Control controlFrom,Control controlTo) {
			ControlReportPeriod controlReportPeriod=new ControlReportPeriod { Name="controlReportPeriod" };
			Rectangle rectangleBlock=Rectangle.Union(controlFrom.Bounds,controlTo.Bounds);
			if(controlFrom.Parent!=controlTo.Parent) {
				rectangleBlock=controlFrom.Bounds;
			}
			Insert(form,controlFrom.Parent!,controlReportPeriod,rectangleBlock,isAbove:false);
			Bind(controlReportPeriod,controlFrom,controlTo);
			return controlReportPeriod;
		}

		///<summary>The row under Open Dental's date range picker; its week buttons (W) give way to the row's arrows.</summary>
		public static ControlReportPeriod AddBelowRangePicker(Form form,ODDateRangePicker odDateRangePicker) {
			ControlReportPeriod controlReportPeriod=new ControlReportPeriod { Name="controlReportPeriod" };
			odDateRangePicker.EnableWeekButtons=false;
			Insert(form,odDateRangePicker.Parent!,controlReportPeriod,odDateRangePicker.Bounds,isAbove:false);
			controlReportPeriod.Bind(() => {
				if(odDateRangePicker.HasEmptyDateTimeFrom() || odDateRangePicker.HasEmptyDateTimeTo() || !odDateRangePicker.IsValid()) {
					return null;
				}
				return (odDateRangePicker.GetDateTimeFrom(),odDateRangePicker.GetDateTimeTo());
			},(dateFrom,dateTo) => {
				odDateRangePicker.SetDateTimeFrom(dateFrom);
				odDateRangePicker.SetDateTimeTo(dateTo);
			});
			odDateRangePicker.CalendarSelectionChanged+=(sender,e) => controlReportPeriod.SyncFromDates();
			odDateRangePicker.Leave+=(sender,e) => controlReportPeriod.SyncFromDates();
			return controlReportPeriod;
		}

		///<summary>The row in place of the window's month buttons ([<] [This] [>]), which are hidden; the window's code that sets them is kept.</summary>
		public static ControlReportPeriod ReplaceMonthButtons(Control butLeft,Control butThis,Control butRight,Control controlFrom,Control controlTo) {
			ControlReportPeriod controlReportPeriod=new ControlReportPeriod { Name="controlReportPeriod",Location=new Point(butLeft.Left,butLeft.Top) };
			butLeft.Visible=false;
			butThis.Visible=false;
			butRight.Visible=false;
			butLeft.Parent!.Controls.Add(controlReportPeriod);
			controlReportPeriod.TabIndex=butLeft.TabIndex;
			Bind(controlReportPeriod,controlFrom,controlTo);
			return controlReportPeriod;
		}

		///<summary>Gives a report window opened outside a modal Reports window (a non-modal report) the range to open with.</summary>
		public static void HandOver(Form form,DateTime dateFrom,DateTime dateTo) {
			ControlReportPeriod? controlReportPeriod=FindRow(form);
			controlReportPeriod?.SetRangeOnShown(dateFrom,dateTo);
		}

		///<summary>The window's period row, or null.</summary>
		public static ControlReportPeriod? FindRow(Control control) {
			foreach(Control controlChild in control.Controls) {
				if(controlChild is ControlReportPeriod controlReportPeriod) {
					return controlReportPeriod;
				}
				ControlReportPeriod? controlReportPeriodFound=FindRow(controlChild);
				if(controlReportPeriodFound!=null) {
					return controlReportPeriodFound;
				}
			}
			return null;
		}

		#region Binding
		private static void Bind(ControlReportPeriod controlReportPeriod,Control controlFrom,Control controlTo) {
			controlReportPeriod.Bind(() => {
				DateTime? dateFrom=GetDate(controlFrom);
				DateTime? dateTo=GetDate(controlTo);
				if(dateFrom==null || dateTo==null) {
					return null;
				}
				return (dateFrom.Value,dateTo.Value);
			},(dateFrom,dateTo) => {
				SetDate(controlFrom,dateFrom);
				SetDate(controlTo,dateTo);
			});
			Subscribe(controlFrom,controlReportPeriod);
			Subscribe(controlTo,controlReportPeriod);
		}

		///<summary>The date an editor shows: a month calendar's selected day, a box's valid date, a date picker's value; null when there is none.</summary>
		internal static DateTime? GetDate(Control control) {
			switch(control) {
				case MonthCalendarOD monthCalendarOD:
					return monthCalendarOD.GetDateSelected().Date;
				case DateTimePicker dateTimePicker:
					return dateTimePicker.Value.Date;
				case ValidDate validDate:
					if(validDate.Text.Trim()=="" || !validDate.IsValid()) {
						return null;
					}
					DateTime date=PIn.Date(validDate.Text);
					return date.Year<1880 ? (DateTime?)null : date.Date;
				default:
					throw new ArgumentException("Not a date editor: "+control.GetType().Name);
			}
		}

		private static void SetDate(Control control,DateTime date) {
			switch(control) {
				case MonthCalendarOD monthCalendarOD:
					monthCalendarOD.SetDateSelected(date);
					break;
				case DateTimePicker dateTimePicker:
					if(date>=dateTimePicker.MinDate && date<=dateTimePicker.MaxDate) {
						dateTimePicker.Value=date;
					}
					break;
				case ValidDate validDate:
					validDate.Text=date.ToShortDateString();
					break;
				default:
					throw new ArgumentException("Not a date editor: "+control.GetType().Name);
			}
		}

		private static void Subscribe(Control control,ControlReportPeriod controlReportPeriod) {
			switch(control) {
				case MonthCalendarOD monthCalendarOD:
					monthCalendarOD.DateChanged+=(sender,e) => controlReportPeriod.SyncFromDates();
					break;
				case DateTimePicker dateTimePicker:
					dateTimePicker.ValueChanged+=(sender,e) => controlReportPeriod.SyncFromDates();
					break;
				default:
					control.TextChanged+=(sender,e) => controlReportPeriod.SyncFromDates();
					break;
			}
		}
		#endregion Binding

		#region Layout
		///<summary>Puts the row above or below the block (the date editors' bounds in parent). It goes to the free place there when the row fits
		///in parent without touching another control; otherwise the controls from that line down move down by the row (above: those beside the
		///block's columns and everything under the block; below: everything from the line down), and parent grows, and its own parent around it,
		///up to the window.</summary>
		private static void Insert(Form form,Control parent,ControlReportPeriod controlReportPeriod,Rectangle rectangleBlock,bool isAbove) {
			int heightRow=controlReportPeriod.Height+UiGrid.ROW_GAP*2;
			int x=rectangleBlock.Left;
			if(x+controlReportPeriod.Width>parent.ClientSize.Width-UiGrid.PAD/2) {
				x=Math.Max(UiGrid.PAD,parent.ClientSize.Width-UiGrid.PAD-controlReportPeriod.Width);
			}
			int dxShort=x+controlReportPeriod.Width+UiGrid.PAD-parent.ClientSize.Width;
			if(dxShort>0) {
				Widen(form,parent,dxShort);//a box narrower than the row (Finance Charge's Date Range)
			}
			Rectangle rectangleFree=isAbove
				? new Rectangle(x,rectangleBlock.Top-heightRow+UiGrid.ROW_GAP,controlReportPeriod.Width,controlReportPeriod.Height)
				: new Rectangle(x,rectangleBlock.Bottom+UiGrid.ROW_GAP,controlReportPeriod.Width,controlReportPeriod.Height);
			if(IsFree(parent,rectangleFree)) {
				controlReportPeriod.Location=rectangleFree.Location;
				parent.Controls.Add(controlReportPeriod);
				return;
			}
			int yLine=isAbove ? rectangleBlock.Top : rectangleBlock.Bottom+1;
			List<(Control Control,Rectangle Bounds)> listMoves=new List<(Control,Rectangle)>();
			foreach(Control control in parent.Controls) {
				bool isMoved;
				if(isAbove) {
					bool isInTheColumns=control.Right>rectangleBlock.Left && control.Left<rectangleBlock.Right;
					isMoved=control.Top>=rectangleBlock.Bottom || (control.Top>=yLine && isInTheColumns);
				}
				else {
					isMoved=control.Top>=yLine;
				}
				listMoves.Add((control,isMoved ? new Rectangle(control.Left,control.Top+heightRow,control.Width,control.Height) : control.Bounds));
			}
			Grow(form,parent,heightRow);
			foreach((Control control,Rectangle bounds) in listMoves) {
				control.Bounds=bounds;
			}
			controlReportPeriod.Location=isAbove
				? new Point(x,rectangleBlock.Top)
				: new Point(x,rectangleBlock.Bottom+UiGrid.ROW_GAP);
			parent.Controls.Add(controlReportPeriod);
		}

		///<summary>Grows control (and the containers around it, up to the window) by dy; the controls around each container that start under it move
		///down with it, keeping their sizes.</summary>
		private static void Grow(Form form,Control control,int dy) {
			if(control==form) {
				form.ClientSize=new Size(form.ClientSize.Width,form.ClientSize.Height+dy);
				return;
			}
			if(control is TabPage && control.Parent is TabControl) {
				control=control.Parent;//a tab page is as tall as its tab control
			}
			Control parent=control.Parent!;
			int yBottom=control.Bottom;
			List<(Control Control,Rectangle Bounds)> listMoves=new List<(Control,Rectangle)>();
			foreach(Control controlSibling in parent.Controls) {
				if(controlSibling==control) {
					listMoves.Add((controlSibling,new Rectangle(control.Left,control.Top,control.Width,control.Height+dy)));
					continue;
				}
				bool isMoved=controlSibling.Top>=yBottom;
				listMoves.Add((controlSibling,isMoved ? new Rectangle(controlSibling.Left,controlSibling.Top+dy,controlSibling.Width,controlSibling.Height) : controlSibling.Bounds));
			}
			Grow(form,parent,dy);
			foreach((Control controlMoved,Rectangle bounds) in listMoves) {
				controlMoved.Bounds=bounds;
			}
		}

		///<summary>Widens control (a box narrower than the row) by dx, and the window when the box would pass its right edge; the controls of the
		///window anchored right move with its edge, as Windows moves them.</summary>
		private static void Widen(Form form,Control control,int dx) {
			if(control==form) {
				form.ClientSize=new Size(form.ClientSize.Width+dx,form.ClientSize.Height);
				return;
			}
			if(control is TabPage && control.Parent is TabControl) {
				control=control.Parent;
			}
			Control parent=control.Parent!;
			int dxParent=control.Right+dx+UiGrid.PAD-parent.ClientSize.Width;
			Rectangle rectangle=new Rectangle(control.Left,control.Top,control.Width+dx,control.Height);
			if(dxParent>0) {
				Widen(form,parent,dxParent);
				if((control.Anchor&AnchorStyles.Right)!=0 && (control.Anchor&AnchorStyles.Left)==0) {
					rectangle.X+=dxParent;//it moved with the edge
				}
			}
			control.Bounds=rectangle;
		}

		///<summary>Whether the rectangle is inside parent's client area (below a group box's title) and touches no other control.</summary>
		private static bool IsFree(Control parent,Rectangle rectangle) {
			int yMin=parent is Form ? UiGrid.PAD/2 : (parent is GroupBox || parent is System.Windows.Forms.GroupBox ? 18 : 2);
			if(rectangle.Top<yMin || rectangle.Left<2 || rectangle.Right>parent.ClientSize.Width-2 || rectangle.Bottom>parent.ClientSize.Height-2) {
				return false;
			}
			Rectangle rectangleInflated=Rectangle.Inflate(rectangle,2,2);
			return !parent.Controls.Cast<Control>().Any(x => x.Bounds.IntersectsWith(rectangleInflated));
		}
		#endregion Layout
	}
}
