// FB-2b-1 (docs/specs/fb2-blockouts-and-mounts.md, section 3): a blockout dragged to another time, operatory or day on the schedule, or
// resized from its bottom edge. Plan works out the new row from what the schedule drew and where it was dropped, without the database;
// CheckFresh, the appointment question and Apply read and write through the existing Schedules methods. The zones of a blockout (its label
// band, its body and its bottom edge) are a pure function of its rectangle, so the panel's hit test is tested without a window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>What a drag on a blockout does.</summary>
	public enum BlockoutDragKind {
		///<summary>Moves the blockout: its start, its day (week view) and the grabbed operatory; its length stays.</summary>
		Move,
		///<summary>Changes its stop time from the bottom edge.</summary>
		Resize,
	}

	///<summary>Where a point falls on a blockout drawn on the schedule.</summary>
	public enum BlockoutZone {
		None,
		///<summary>The top increment, where its type's name is drawn: a double-click edits the blockout.</summary>
		Label,
		///<summary>The rest: a double-click books an appointment, unless the type blocks scheduling.</summary>
		Body,
		///<summary>The bottom edge: a drag resizes it.</summary>
		Bottom,
	}

	///<summary>The new row a drop gives, or the reason it is refused, or that nothing changed.</summary>
	public class BlockoutMovePlan {
		///<summary>The blockout as it would be saved; null when refused or unchanged.</summary>
		public Schedule? ScheduleNew;
		///<summary>Why the drop is refused (not translated), or null.</summary>
		public string? Refusal;
		///<summary>The drop leaves the blockout where it was: nothing to write.</summary>
		public bool IsUnchanged;
	}

	///<summary>Moving and resizing a blockout by dragging it on the schedule (FB-2b-1).</summary>
	public static class BlockoutMove {
		public const string TEXT_PAST_MIDNIGHT="This Blockout would go past midnight.";
		public const string TEXT_OP_COVERED="The blockout already covers that operatory.";
		public const string TEXT_OTHER_CLINIC="That operatory belongs to another clinic.";
		public const string TEXT_CHANGED="This blockout was changed on another computer.";

		#region Plan (pure)
		///<summary>The time rounded to the nearest increment of the view (5, 10 or 15 minutes), as an appointment's drop is rounded.</summary>
		public static TimeSpan Snap(TimeSpan timeSpan,double minPerIncr) {
			if(minPerIncr<=0) {
				return timeSpan;
			}
			double increments=Math.Round(timeSpan.TotalMinutes/minPerIncr);
			return ODTimeSpan.FromMinutes(increments*minPerIncr);
		}

		///<summary>The blockout after the drop. scheduleDrawn is the row the schedule drew; opNumGrabbed the operatory it was grabbed in. For a
		///move, timeNew is the new start before rounding, and dateNew and opNumNew where it was dropped; for a resize, timeNew is the new stop
		///before rounding and the day and operatory stay. getClinicNum gives an operatory's clinic, so a blockout never crosses clinics.</summary>
		public static BlockoutMovePlan Plan(Schedule scheduleDrawn,long opNumGrabbed,DateTime dateNew,TimeSpan timeNew,long opNumNew,BlockoutDragKind kind,
			double minPerIncr,Func<long,long> getClinicNum)
		{
			Schedule scheduleNew=scheduleDrawn.Copy();
			TimeSpan length=scheduleDrawn.StopTime-scheduleDrawn.StartTime;
			if(kind==BlockoutDragKind.Resize) {
				TimeSpan stop=Snap(timeNew,minPerIncr);
				TimeSpan stopMin=scheduleDrawn.StartTime+ODTimeSpan.FromMinutes(Math.Max(minPerIncr,5));
				if(stop<stopMin) {
					stop=stopMin;//never shorter than one increment
				}
				scheduleNew.StopTime=stop;
			}
			else {
				scheduleNew.StartTime=Snap(timeNew,minPerIncr);
				scheduleNew.StopTime=scheduleNew.StartTime+length;
				scheduleNew.SchedDate=dateNew.Date;
				if(opNumNew!=opNumGrabbed && opNumNew!=0) {
					if(scheduleDrawn.Ops.Contains(opNumNew)) {
						return new BlockoutMovePlan { Refusal=TEXT_OP_COVERED };
					}
					if(getClinicNum(opNumNew)!=getClinicNum(opNumGrabbed)) {
						return new BlockoutMovePlan { Refusal=TEXT_OTHER_CLINIC };
					}
					scheduleNew.Ops=scheduleDrawn.Ops.Select(x => x==opNumGrabbed ? opNumNew : x).ToList();
				}
			}
			if(IsSamePlace(scheduleDrawn,scheduleNew)) {
				return new BlockoutMovePlan { IsUnchanged=true };
			}
			if(scheduleNew.StartTime<TimeSpan.Zero || scheduleNew.StopTime>=TimeSpan.FromDays(1)) {
				return new BlockoutMovePlan { Refusal=TEXT_PAST_MIDNIGHT };//as Paste refuses it
			}
			return new BlockoutMovePlan { ScheduleNew=scheduleNew };
		}

		///<summary>Same day, start, stop and operatories.</summary>
		public static bool IsSamePlace(Schedule schedule1,Schedule schedule2) {
			return schedule1.SchedDate.Date==schedule2.SchedDate.Date
				&& schedule1.StartTime==schedule2.StartTime
				&& schedule1.StopTime==schedule2.StopTime
				&& schedule1.Ops.OrderBy(x => x).SequenceEqual(schedule2.Ops.OrderBy(x => x));
		}

		///<summary>Null when the row in the database is still the one the schedule drew; otherwise (gone, or its stamp, place, type or operatories
		///changed) the reason, TEXT_CHANGED.</summary>
		public static string? CheckFresh(Schedule scheduleDrawn,Schedule? scheduleCurrent) {
			if(scheduleCurrent==null
				|| scheduleCurrent.DateTStamp!=scheduleDrawn.DateTStamp
				|| scheduleCurrent.BlockoutType!=scheduleDrawn.BlockoutType
				|| scheduleCurrent.SchedType!=scheduleDrawn.SchedType
				|| !IsSamePlace(scheduleCurrent,scheduleDrawn))
			{
				return TEXT_CHANGED;
			}
			return null;
		}

		///<summary>Where the point falls on a blockout drawn in rectangle (any one frame of reference). heightIncrement is the height of one
		///increment of the view: the label band. heightBottom is the resize band at the bottom edge (scaled with the screen), which wins
		///over the label band on a short blockout.</summary>
		public static BlockoutZone GetZone(RectangleF rectangle,PointF point,float heightIncrement,float heightBottom) {
			if(!rectangle.Contains(point)) {
				return BlockoutZone.None;
			}
			if(point.Y>rectangle.Bottom-heightBottom) {
				return BlockoutZone.Bottom;
			}
			if(point.Y<rectangle.Top+heightIncrement) {
				return BlockoutZone.Label;
			}
			return BlockoutZone.Body;
		}

		///<summary>The resize band at the bottom of a blockout this tall, as for an appointment (4, 6 or 8 pixels at 100%), times the scale.</summary>
		public static float GetHeightBottomBand(float heightRectangle,float scale) {
			if(heightRectangle<15*scale) {
				return 4*scale;
			}
			if(heightRectangle<25*scale) {
				return 6*scale;
			}
			return 8*scale;
		}

		///<summary>Appointments (scheduled, complete or ASAP) the new place covers in its operatories that the old place did not.</summary>
		public static List<Appointment> GetNewlyCovered(List<Appointment> listAppointments,Schedule scheduleOld,Schedule scheduleNew) {
			return listAppointments.FindAll(x => IsCovered(x,scheduleNew) && !IsCovered(x,scheduleOld));
		}

		///<summary>Appointments whose type must be inside a blockout of this type (Block Scheduling) that the old place held and the new does not.</summary>
		public static List<Appointment> GetLeftOutside(List<Appointment> listAppointments,Schedule scheduleOld,Schedule scheduleNew,
			Func<long,AppointmentType?> getAppointmentType)
		{
			return listAppointments.FindAll(x => IsCovered(x,scheduleOld) && !IsCovered(x,scheduleNew)
				&& IsRestrictedTo(getAppointmentType(x.AppointmentTypeNum),scheduleOld.BlockoutType));
		}

		private static bool IsRestrictedTo(AppointmentType? appointmentType,long blockoutTypeDefNum) {
			if(appointmentType==null || string.IsNullOrWhiteSpace(appointmentType.BlockoutTypes)) {
				return false;
			}
			return appointmentType.BlockoutTypes.Split(',')
				.Any(x => long.TryParse(x.Trim(),NumberStyles.Integer,CultureInfo.InvariantCulture,out long defNum) && defNum==blockoutTypeDefNum);
		}

		private static bool IsCovered(Appointment appointment,Schedule schedule) {
			if(!appointment.AptStatus.In(ApptStatus.Scheduled,ApptStatus.Complete,ApptStatus.ASAP)) {
				return false;
			}
			if(appointment.AptDateTime.Date!=schedule.SchedDate.Date || !schedule.Ops.Contains(appointment.Op)) {
				return false;
			}
			TimeSpan start=appointment.AptDateTime.TimeOfDay;
			TimeSpan stop=start+TimeSpan.FromMinutes(appointment.Pattern.Length*5);
			return start<schedule.StopTime && stop>schedule.StartTime;
		}

		///<summary>The question to ask before the drop, or null: how many appointments a blockout that blocks scheduling would newly cover, and how
		///many appointments that must be in it would be left outside, with their times and no patient names (section 3.1, step 7).</summary>
		public static string? GetAppointmentQuestion(List<Appointment> listNewlyCovered,List<Appointment> listLeftOutside,Func<string,string> translate) {
			List<string> listParts=new List<string>();
			if(listNewlyCovered.Count>0) {
				listParts.Add(string.Format(translate("This blockout blocks scheduling and would cover {0} appointment(s): {1}."),
					listNewlyCovered.Count,GetTimes(listNewlyCovered)));
			}
			if(listLeftOutside.Count>0) {
				listParts.Add(string.Format(translate("{0} appointment(s) of a type that belongs in this blockout would be left outside it: {1}."),
					listLeftOutside.Count,GetTimes(listLeftOutside)));
			}
			if(listParts.Count==0) {
				return null;
			}
			return string.Join("\r\n",listParts)+"\r\n"+translate("Move the blockout anyway?");
		}

		private static string GetTimes(List<Appointment> listAppointments) {
			return string.Join(", ",listAppointments.OrderBy(x => x.AptDateTime).Select(x => x.AptDateTime.ToShortTimeString()));
		}

		///<summary>The audit text: the type and both places, invariant dates and times.</summary>
		public static string GetLogText(Schedule scheduleOld,Schedule scheduleNew,BlockoutDragKind kind,Func<long,string> getTypeName,
			Func<long,string> getOpName)
		{
			string verb=(kind==BlockoutDragKind.Resize ? "resized" : "moved");
			return "Blockout of type "+getTypeName(scheduleOld.BlockoutType)+" "+verb+" from "+GetPlace(scheduleOld,getOpName)
				+", to "+GetPlace(scheduleNew,getOpName);
		}

		private static string GetPlace(Schedule schedule,Func<long,string> getOpName) {
			string ops=string.Join(", ",schedule.Ops.OrderBy(x => x).Select(getOpName));
			return schedule.SchedDate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+" "
				+(DateTime.MinValue+schedule.StartTime).ToString("HH:mm",CultureInfo.InvariantCulture)+"-"
				+(DateTime.MinValue+schedule.StopTime).ToString("HH:mm",CultureInfo.InvariantCulture)
				+(schedule.Ops.Count>1 ? ", operatories " : ", operatory ")+ops;
		}
		#endregion Plan (pure)

		#region Database
		///<summary>The blockout and its operatories as the database has them now, or null when it is gone.</summary>
		public static Schedule? GetFromDb(long scheduleNum) {
			Meth.NoCheckMiddleTierRole();//composes remoted methods
			return Schedules.GetByScheduleNum(new List<long> { scheduleNum }).FirstOrDefault();
		}

		///<summary>The question of GetAppointmentQuestion for this drop, read from the appointments of the old and new days in both places'
		///operatories; null when there is nothing to ask.</summary>
		public static string? GetAppointmentQuestion(Schedule scheduleOld,Schedule scheduleNew,Func<string,string> translate) {
			Meth.NoCheckMiddleTierRole();
			List<long> listOpNums=scheduleOld.Ops.Union(scheduleNew.Ops).ToList();
			List<Appointment> listAppointments=Appointments.GetAppointmentsForOpsByPeriod(listOpNums,scheduleOld.SchedDate.Date,scheduleOld.SchedDate.Date);
			if(scheduleNew.SchedDate.Date!=scheduleOld.SchedDate.Date) {
				listAppointments.AddRange(Appointments.GetAppointmentsForOpsByPeriod(listOpNums,scheduleNew.SchedDate.Date,scheduleNew.SchedDate.Date));
			}
			List<Appointment> listNewlyCovered=new List<Appointment>();
			if(Schedules.IsAppointmentBlocking(scheduleNew.BlockoutType)) {
				listNewlyCovered=GetNewlyCovered(listAppointments,scheduleOld,scheduleNew);
			}
			List<Appointment> listLeftOutside=GetLeftOutside(listAppointments,scheduleOld,scheduleNew,x => x==0 ? null : AppointmentTypes.GetOne(x));
			return GetAppointmentQuestion(listNewlyCovered,listLeftOutside,translate);
		}

		///<summary>Saves the moved or resized blockout over scheduleOld (as read from the database), signals the workstations showing the old
		///and the new place, and writes the audit entry under the permission that covered it (Blockout Edit, or Blockouts Flagged).</summary>
		public static void Apply(Schedule scheduleNew,Schedule scheduleOld,BlockoutDragKind kind) {
			Meth.NoCheckMiddleTierRole();
			Api.AppointmentsArea.AppointmentCalls.CheckDirect("BlockoutMove.Apply");//ScheduleSaves.MoveBlockout
			Schedule scheduleOldCopy=scheduleOld.Copy();//Update sorts both lists of operatories
			Schedules.Update(scheduleNew,scheduleOld.Copy(),validate:true,hasSignal:true);
			if(scheduleOldCopy.SchedDate.Date!=scheduleNew.SchedDate.Date || !scheduleOldCopy.Ops.OrderBy(x => x).SequenceEqual(scheduleNew.Ops.OrderBy(x => x))) {
				Signalods.SetInvalidSched(scheduleOldCopy);//Update signals only the new place
			}
			string logText=GetLogText(scheduleOldCopy,scheduleNew,kind,x => Defs.GetName(DefCat.BlockoutTypes,x),Operatories.GetOpName);
			SecurityLogs.MakeLogEntry(BlockoutPerms.GetPermType(BlockoutAction.Edit,scheduleNew),0,logText);
		}
		#endregion Database
	}
}
