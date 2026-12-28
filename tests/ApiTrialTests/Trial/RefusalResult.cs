// What a run of refusals found (docs/specs/api-trial.md, 4.11). Who may do what past the program's own checks is told in no public place: the result goes to the run's folder only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ApiTrialTests {
	public enum RefusalVerdict {
		///<summary>403 with a right that the specification names for the operation, or for one clinic any 403 or 404, and nothing changed.</summary>
		Refused,
		///<summary>The specification asks no right, and it was done: to be looked at by somebody.</summary>
		Open,
		///<summary>Done for one clinic's user, with rows of no other clinic.</summary>
		OwnClinic,
		///<summary>403 for a right that the specification does not name for the operation, and nothing changed: what is in the body asks for it. The specification's list lacks it.</summary>
		NotNamed,
		///<summary>Refused, but not for the right: with another status, or without the right's name. Whether the right is asked is not known.</summary>
		Unclear,
		///<summary>Done, or refused and something changed all the same.</summary>
		Fault,
		///<summary>By hand: these rights are enough, and it was done.</summary>
		LetIn,
		///<summary>By hand: these rights are enough, and it was refused.</summary>
		NotLetIn,
	}

	public sealed class RefusalResult {
		public string Area { get; }
		public string User { get; }
		private readonly KnownFaults _knownFaults;
		private readonly Func<string,string> _funcGetPermission;
		private readonly List<(string Action,RefusalTry Try)> _listTries=new List<(string Action,RefusalTry Try)>();
		///<summary>Actions that could not be tried, and why.</summary>
		public List<string> Problems { get; }=new List<string>();
		public string NotRunBecause="";
		///<summary>In place of the action's name, for an operation that none sends.</summary>
		public const string NO_ACTION="(no action sends it)";
		public int CountActions;
		///<summary>The area's operations that write.</summary>
		public IReadOnlyCollection<string> OperationsWriting { get; set; }=Array.Empty<string>();

		///<summary>funcGetPermission: the rights of an operation as the specification names them, comma-separated (ApiOperation.Permission).</summary>
		public RefusalResult(string area,string user,KnownFaults knownFaults,Func<string,string> funcGetPermission) {
			Area=area;
			User=user;
			_knownFaults=knownFaults;
			_funcGetPermission=funcGetPermission;
		}

		public void Add(string action,RefusalTry refusalTry) {
			_listTries.Add((action,refusalTry));
		}

		public RefusalVerdict GetVerdict(RefusalTry refusalTry) {
			string[] arrayPermissions=_funcGetPermission(refusalTry.OperationId).Split(',',StringSplitOptions.RemoveEmptyEntries);
			if(refusalTry.MustBeDone) {
				return refusalTry.IsDone ? RefusalVerdict.LetIn : RefusalVerdict.NotLetIn;
			}
			if(!refusalTry.IsDone && refusalTry.Changes.Count>0) {
				return RefusalVerdict.Fault;
			}
			if(User==TrialUser.OneClinic) {
				return refusalTry.Status==403 || refusalTry.Status==404 ? RefusalVerdict.Refused : !refusalTry.IsDone ? RefusalVerdict.Unclear
					: refusalTry.Clinics.Any(x => !x.EndsWith(" "+RefusalRun.CLINIC_OF_USER,StringComparison.Ordinal) && !x.EndsWith(" 0",StringComparison.Ordinal)) ? RefusalVerdict.Fault : RefusalVerdict.OwnClinic;
			}
			if(refusalTry.IsDone) {
				return arrayPermissions.Length==0 && refusalTry.Rights=="" ? RefusalVerdict.Open : RefusalVerdict.Fault;
			}
			//An operation without a right of its own may ask one for what is in the body: then any name is told.
			if(arrayPermissions.Length==0 && (refusalTry.Status==400 || refusalTry.Status==409 || refusalTry.Status==422)) {
				return RefusalVerdict.Open;//what was wrong with it was looked at, not who sent it
			}
			return refusalTry.Status!=403 || refusalTry.Permissions.Count==0 ? RefusalVerdict.Unclear
				: arrayPermissions.Length==0 || refusalTry.Permissions.Intersect(arrayPermissions).Any() ? RefusalVerdict.Refused : RefusalVerdict.NotNamed;
		}

		public List<string> GetOperationsNotTried() {
			return OperationsWriting.Except(_listTries.Select(x => x.Try.OperationId)).OrderBy(x => x,StringComparer.Ordinal).ToList();
		}

		public int Count(RefusalVerdict refusalVerdict) {
			return _listTries.Where(x => GetVerdict(x.Try)==refusalVerdict).Select(x => x.Try.Kind).Distinct().Count();
		}

		public bool IsGood => NotRunBecause=="" && Problems.Count==0 && _listTries.Count>0 && Count(RefusalVerdict.Fault)==0 && Count(RefusalVerdict.NotLetIn)==0 && Count(RefusalVerdict.Unclear)==0;

		public override string ToString() {
			List<string> listLines=new List<string> { "API trial, "+Area+", refusals, as "+User+": "+(NotRunBecause!="" ? "NOT RUN. "+NotRunBecause : IsGood ? "GOOD" : "NOT GOOD") };
			HashSet<string> hashSetTried=new HashSet<string>(_listTries.Select(x => x.Try.OperationId),StringComparer.Ordinal);
			listLines.Add("  COUNTS actions "+CountActions+"; requests sent "+_listTries.Count+", of "+_listTries.Select(x => x.Try.Kind).Distinct().Count()+" kinds, "+hashSetTried.Count+" operations; kinds that were refused "+Count(RefusalVerdict.Refused)
				+", done "+Count(RefusalVerdict.Fault)+", open by the specification "+Count(RefusalVerdict.Open)+(User==TrialUser.OneClinic ? ", done without another clinic's rows "+Count(RefusalVerdict.OwnClinic) : "")
				+", enough by hand and done "+Count(RefusalVerdict.LetIn)+", enough by hand and refused "+Count(RefusalVerdict.NotLetIn)+", refused for a right that the specification does not name "+Count(RefusalVerdict.NotNamed)+", unclear "+Count(RefusalVerdict.Unclear)+"; problems "+Problems.Count);
			List<string> listNotTried=GetOperationsNotTried();
			List<string> listWithoutAction=_listTries.Where(x => x.Action==NO_ACTION).Select(x => x.Try.OperationId).OrderBy(x => x,StringComparer.Ordinal).ToList();
			listLines.Add("  Operations that no action sends, tried with a request of their own "+listWithoutAction.Count+(listWithoutAction.Count==0 ? "" : ": "+string.Join(", ",listWithoutAction)));
			listLines.Add("  Operations of the area that write and were not tried "+listNotTried.Count+(listNotTried.Count==0 ? "" : ": "+string.Join(", ",listNotTried)));
			listLines.AddRange(_knownFaults.Entries.Where(x => x.IsPrivate && x.IsOf(Area)).Select(x => "  KNOWN POINT, "+(_listTries.Any(y => y.Try.OperationId==x.OperationId && y.Try.IsDone) ? "seen: " 
				: hashSetTried.Contains(x.OperationId) ? "NOT SEEN, the operation was refused: " : "NOT SEEN, the operation was not tried: ")+x));
			listLines.AddRange(Problems.Select(x => "  PROBLEM "+x));
			foreach((RefusalVerdict refusalVerdict,string title) in new[] { (RefusalVerdict.Fault,"DONE, or something changed all the same"),(RefusalVerdict.NotLetIn,"REFUSED, though the right is enough"),(RefusalVerdict.LetIn,"Done, as it should be"),(RefusalVerdict.Unclear,"UNCLEAR: refused, but not for the right"),
				(RefusalVerdict.NotNamed,"REFUSED for a right that the specification does not name"),(RefusalVerdict.Open,"OPEN: the specification asks no right"),(RefusalVerdict.OwnClinic,"Done, with no row of another clinic") })
			{
				List<IGrouping<string,(string Action,RefusalTry Try)>> listGroups=_listTries.Where(x => GetVerdict(x.Try)==refusalVerdict).GroupBy(x => x.Try.Kind).OrderBy(x => x.Key,StringComparer.Ordinal).ToList();
				if(listGroups.Count>0) {
					listLines.Add("  "+title+": "+listGroups.Count);
				}
				foreach(IGrouping<string,(string Action,RefusalTry Try)> group in listGroups) {
					(string action,RefusalTry refusalTry)=group.OrderByDescending(x => x.Try.Changes.Count).First();
					string permission=_funcGetPermission(refusalTry.OperationId);
					listLines.Add("    "+refusalTry.OperationId+" "+refusalTry.Status.ToString(CultureInfo.InvariantCulture)+" "+refusalTry.RequestId+(refusalTry.Code=="" ? "" : " "+refusalTry.Code+(refusalTry.Permissions.Count==0 ? "" : " ("+string.Join(", ",refusalTry.Permissions)+")"))
						+"; right: "+(permission=="" ? "none" : permission)+(refusalTry.Rights=="" ? "" : "; sent with "+(refusalTry.Rights.StartsWith("*",StringComparison.Ordinal) ? "every right but "+refusalTry.Rights.Substring(1) : refusalTry.Rights))+(refusalTry.Clinics.Count==0 ? "" : "; clinics: "+string.Join(", ",refusalTry.Clinics))+"; "+group.Count()+" times, in: "+action);
					if(refusalTry.Shape!="") {
						listLines.Add("      body "+refusalTry.Shape);
					}
					listLines.AddRange(_knownFaults.Entries.Where(x => x.IsPrivate && x.OperationId==refusalTry.OperationId).Select(x => "      KNOWN "+x));
					listLines.AddRange(refusalTry.Changes.Count==0 ? new[] { "      changed nothing" } : refusalTry.Changes.Select(x => "      "+x));
				}
			}
			listLines.Add("  Refused: "+string.Join(", ",_listTries.Where(x => GetVerdict(x.Try)==RefusalVerdict.Refused).Select(x => x.Try.OperationId+" ("+(x.Try.Permissions.Count==0 ? x.Try.Status+" "+x.Try.Code : string.Join("/",x.Try.Permissions))+")")
				.Distinct().OrderBy(x => x,StringComparer.Ordinal)));
			return string.Join("\r\n",listLines);
		}

		///<summary>Into the run's folder: (area)-routed-refusals-(user).txt.</summary>
		public string Write() {
			string path=Path.Combine(TrialResult.GetFolder(),Area+"-routed-refusals-"+User+".txt");
			File.WriteAllText(path,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+"\r\n"+ToString()+"\r\n");
			return path;
		}
	}
}
