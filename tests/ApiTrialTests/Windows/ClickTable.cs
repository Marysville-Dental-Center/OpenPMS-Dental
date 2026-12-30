// The table of the clicks (ClickRun) beside the numbers that docs/port-notes/CLICKS.md counts by code: the list by which both sides judge how fast the release is (docs/specs/complete-run.md, "The clicks").
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using MySqlConnector;

namespace ApiTrialTests.Windows {
	///<summary>A line of clicks.tsv. Null: not counted.</summary>
	public sealed class ClickCounted {
		public string Click { get; }
		public int? Requests { get; }
		public int? Chain { get; }
		public int? Waited { get; }

		private ClickCounted(string[] arrayFields) {
			static int? ToNum(string text) => text=="" ? (int?)null : int.Parse(text,CultureInfo.InvariantCulture);
			Click=arrayFields[0];
			Requests=ToNum(arrayFields[1]);
			Chain=ToNum(arrayFields[2]);
			Waited=ToNum(arrayFields[3]);
		}

		public static List<ClickCounted> ReadFile(string path) {
			return Tsv.Read(path,4).Select(x => new ClickCounted(x)).ToList();
		}
	}

	public sealed class ClickRow {
		public ClickCounted Counted { get; }
		///<summary>Those that count: not the first time of a click, but every start of the program.</summary>
		public List<ClickResult> Done { get; }
		public ClickResult? First { get; }
		public string Requests { get; }="";
		public string Chain { get; }="";
		public string Waited { get; }="";
		public double MsMedian { get; }
		public double MsSlowest { get; }
		public double MsBusy { get; }
		public double MsOutside { get; }
		public double MsCompiled { get; }
		///<summary>Where the measured number is another one than the counted: a find.</summary>
		public string Differs { get; }="";
		public List<string> Problems { get; }

		public ClickRow(ClickCounted clickCounted,List<ClickResult> listClickResults) {
			Counted=clickCounted;
			List<ClickResult> listOfClick=listClickResults.FindAll(x => x.Click==clickCounted.Click && x.Why!=ClickResult.BEGINS);
			bool isStart=clickCounted.Click==ClickRun.CLICK_START;
			First=isStart ? null : listOfClick.Find(x => x.Round==0 && x.Why=="");
			Done=listOfClick.FindAll(x => x.Why=="" && (isStart || x.Round>0));
			Problems=listOfClick.Where(x => x.Why!="").Select(x => x.Why)
				.Concat(listOfClick.SelectMany(x => x.Exceptions))
				.Concat(listOfClick.SelectMany(x => x.Requests).Where(x => x.Status==0 || x.Status>=400).Select(x => x.Operation+" "+x.Status))
				.Concat(listOfClick.SelectMany(x => x.Messages).Select(x => "says: "+x))
				.GroupBy(x => x).Select(x => x.Key+(x.Count()>1 ? " ("+x.Count()+" times)" : "")).ToList();
			if(Done.Count==0) {
				Problems.Add("not measured");
				return;
			}
			List<string> listDiffers=new List<string>();
			string Say(Func<ClickResult,int> func,int? countCounted,string what) {
				List<int> listNums=Done.Select(func).OrderBy(x => x).ToList();
				if(countCounted!=null && GetMedian(listNums.Select(x => (double)x).ToList())!=countCounted.Value) {
					listDiffers.Add(what);
				}
				return listNums[0]==listNums[^1] ? listNums[0].ToString(CultureInfo.InvariantCulture) : listNums[0]+" to "+listNums[^1];
			}
			Requests=Say(x => x.GetOfClick().Count,clickCounted.Requests,"requests");
			Chain=Say(x => ClickResult.CountChain(x.GetOfClick()),clickCounted.Chain,"one after another");
			Waited=Say(x => x.CountWaited,clickCounted.Waited,"the window waits");
			Differs=string.Join(", ",listDiffers);
			MsMedian=GetMedian(Done.Select(x => x.MsDone).ToList());
			MsSlowest=Done.Max(x => x.MsDone);
			MsBusy=GetMedian(Done.Select(x => x.MsBusy).ToList());
			MsOutside=GetMedian(Done.Select(x => x.MsOutside).ToList());
			MsCompiled=GetMedian(Done.Select(x => x.MsCompiled).ToList());
		}

		///<summary>Of an even number the lower one of the middle, so that it is always one that was measured.</summary>
		public static double GetMedian(List<double> listNums) {
			return listNums.OrderBy(x => x).ElementAt((listNums.Count-1)/2);
		}

		///<summary>Its requests in time, of the time in the middle: a "|" before one that was sent after the answer to all before it.</summary>
		public string DescribeRequests() {
			ClickResult? clickResult=Done.OrderBy(x => x.MsDone).ElementAtOrDefault((Done.Count-1)/2);
			if(clickResult==null) {
				return "";
			}
			StringBuilder stringBuilder=new StringBuilder();
			double msEnd=0;
			foreach(SentTime sentTime in clickResult.Requests.OrderBy(x => x.MsStart)) {
				stringBuilder.Append(stringBuilder.Length==0 ? "" : sentTime.MsStart>=msEnd ? " | " : ", ").Append(sentTime.IsByItself ? "(by itself) " : sentTime.IsWindowWaiting ? "(waits) " : "").Append(sentTime.Operation)
					.Append(' ').Append(sentTime.MsStart.ToString("0",CultureInfo.InvariantCulture)).Append('-').Append(sentTime.MsEnd.ToString("0",CultureInfo.InvariantCulture));
				msEnd=Math.Max(msEnd,sentTime.MsEnd);
			}
			return stringBuilder.ToString();
		}

		///<summary>Who asked for those that the window waits for.</summary>
		public string DescribeWays() {
			return string.Join(" || ",Done.SelectMany(x => x.Requests).Where(x => x.IsWindowWaiting).Select(x => x.Operation+": "+x.Way).Distinct());
		}
	}

	public sealed class ClickTable {
		private readonly List<ClickRow> _listClickRows;
		private readonly string _ended;

		public ClickTable(List<ClickCounted> listClickCounteds,List<ClickResult> listClickResults,string ended) {
			_listClickRows=listClickCounteds.ConvertAll(x => new ClickRow(x,listClickResults));
			_ended=ended;
		}

		public IReadOnlyList<ClickRow> Rows => _listClickRows;
		///<summary>Every click was done, and nothing went wrong in one. A number other than the counted is a find, and no fault of the run.</summary>
		public bool IsGood => _ended=="" && _listClickRows.All(x => x.Done.Count>0 && x.Problems.All(y => y.StartsWith("says: ",StringComparison.Ordinal)));

		public override string ToString() {
			return "API trial, Clicks: "+_listClickRows.Count(x => x.Done.Count>0)+" of "+_listClickRows.Count+" measured, "+_listClickRows.Count(x => x.Differs!="")+" not as counted"
				+(_ended=="" ? "" : "; ended before the end: "+Regex.Replace(_ended,@"\s+"," "))+": "+(IsGood ? "GOOD" : "NOT GOOD");
		}

		///<summary>Clicks.tsv, and Clicks-routed.txt with the summary. Returns the path of the first.</summary>
		public string Write(string folder,string userName) {
			static string Field(object? value) => Regex.Replace(Convert.ToString(value,CultureInfo.InvariantCulture)??"",@"[\t\r\n]+"," ");
			static string Ms(double ms) => ms.ToString("0",CultureInfo.InvariantCulture);
			StringBuilder stringBuilder=new StringBuilder("Click\tRequests\tcounted\tOne after another\tcounted\tThe window waits\tcounted\tNot as counted\tms, median\tms, slowest\tms, first time\tms the window takes no click\tms outside every request\tms compiled (all threads)\tMeasured\tProblems\tRequests in time\tWho waits\r\n");
			foreach(ClickRow clickRow in _listClickRows) {
				stringBuilder.Append(string.Join("\t",new object?[] { clickRow.Counted.Click,clickRow.Requests,clickRow.Counted.Requests,clickRow.Chain,clickRow.Counted.Chain,clickRow.Waited,clickRow.Counted.Waited,clickRow.Differs,
					Ms(clickRow.MsMedian),Ms(clickRow.MsSlowest),clickRow.First==null ? "" : Ms(clickRow.First.MsDone),Ms(clickRow.MsBusy),Ms(clickRow.MsOutside),Ms(clickRow.MsCompiled),clickRow.Done.Count,string.Join(" || ",clickRow.Problems),clickRow.DescribeRequests(),clickRow.DescribeWays() }
					.Select(Field))+"\r\n");
			}
			string path=Path.Combine(folder,"Clicks.tsv");
			File.WriteAllText(path,stringBuilder.ToString(),new UTF8Encoding(true));
			File.WriteAllText(Path.Combine(folder,"Clicks-routed"+(userName==TrialUser.Administrator ? "" : "-"+userName)+".txt"),DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+"\r\n"+this+"\r\n",
				new UTF8Encoding(true));
			return path;
		}
	}

	///<summary>Which made-up rows of the start the clicks open.</summary>
	public static class ClickRows {
		///<summary>Nobody with a pop-up in the family: it would stand before the click.</summary>
		private const string PATIENT_GOOD="patient.PatStatus=0 AND NOT EXISTS(SELECT 1 FROM popup INNER JOIN patient member ON member.PatNum=popup.PatNum WHERE member.Guarantor=patient.Guarantor)";

		///<summary>The user begins in the clinic of the appointment: without a clinic there is no schedule. The kit's next reset undoes it.</summary>
		public static ClickKeys Find(TrialDatabaseAddress trialDatabaseAddress,long patNum,string userName) {
			using MySqlConnection mySqlConnection=trialDatabaseAddress.Open();
			ClickKeys clickKeys=new ClickKeys { PatNum=patNum };
			object?[] Read(string command) {
				using MySqlCommand mySqlCommand=new MySqlCommand(command,mySqlConnection);
				mySqlCommand.Parameters.AddWithValue("@patNum",patNum);
				using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
				object?[] arrayValues=new object?[mySqlDataReader.FieldCount];
				if(mySqlDataReader.Read()) {
					mySqlDataReader.GetValues(arrayValues!);
				}
				return arrayValues;
			}
			static long ToNum(object? value) => value==null || value is DBNull ? 0 : Convert.ToInt64(value,CultureInfo.InvariantCulture);
			clickKeys.LName=Read("SELECT LName FROM patient WHERE PatNum=@patNum")[0] as string??"";
			object?[] arrayOther=Read("SELECT PatNum,LName FROM patient WHERE "+PATIENT_GOOD+" AND Guarantor<>(SELECT p.Guarantor FROM patient p WHERE p.PatNum=@patNum) AND LENGTH(LName)>2 ORDER BY "
				+"EXISTS(SELECT 1 FROM appointment WHERE appointment.PatNum=patient.PatNum) DESC,PatNum LIMIT 1");
			clickKeys.PatNumOther=ToNum(arrayOther[0]);
			clickKeys.LNameOther=arrayOther[1] as string??"";
			object?[] arrayAppointment=Read("SELECT AptNum,DATE(AptDateTime),operatory.ClinicNum FROM appointment INNER JOIN patient ON patient.PatNum=appointment.PatNum "
				+"INNER JOIN operatory ON operatory.OperatoryNum=appointment.Op AND operatory.IsHidden=0 WHERE "+PATIENT_GOOD+" AND AptStatus=1 "
				+"AND AptDateTime>'1900-01-01' ORDER BY operatory.ClinicNum<>0 DESC,appointment.PatNum=@patNum DESC,AptDateTime DESC LIMIT 1");
			using(MySqlCommand mySqlCommandClinic=new MySqlCommand("UPDATE userod SET ClinicNum=@clinicNum WHERE UserName=@name;DELETE FROM userodpref WHERE FkeyType=1 AND UserNum IN(SELECT UserNum FROM userod WHERE UserName=@name);"
				+"UPDATE preference SET ValueString='User' WHERE PrefName='ClinicTrackLast'",mySqlConnection))//1: the clinic last used (UserOdFkeyType.ClinicLast)
			{
				mySqlCommandClinic.Parameters.AddWithValue("@clinicNum",ToNum(arrayAppointment.ElementAtOrDefault(2)));
				mySqlCommandClinic.Parameters.AddWithValue("@name",userName);
				mySqlCommandClinic.ExecuteNonQuery();
			}
			clickKeys.AptNum=ToNum(arrayAppointment[0]);
			clickKeys.AptDate=arrayAppointment[1] is DateTime dateTime ? dateTime : DateTime.MinValue;
			//A completed one shows in the Chart and in the account, and can be paid.
			object?[] arrayProcedure=Read("SELECT ProcNum,procedurelog.PatNum FROM procedurelog INNER JOIN patient ON patient.PatNum=procedurelog.PatNum WHERE "+PATIENT_GOOD+" AND ProcStatus=2 AND ProcFee>50 AND IsLocked=0 "
				+"AND ProcNumLab=0 ORDER BY procedurelog.PatNum=@patNum DESC,ProcDate DESC LIMIT 1");
			clickKeys.ProcNum=ToNum(arrayProcedure[0]);
			clickKeys.PatNumOfProc=ToNum(arrayProcedure[1]);
			(long claimNum,long patNumOfClaim) FindClaim(string status,long claimNumNot) {
				object?[] arrayClaim=Read("SELECT ClaimNum,claim.PatNum FROM claim INNER JOIN patient ON patient.PatNum=claim.PatNum WHERE "+PATIENT_GOOD+" AND ClaimType IN('P','S') AND ClaimStatus IN("+status+") AND ClaimNum<>"+claimNumNot
					+" AND EXISTS(SELECT 1 FROM claimproc WHERE claimproc.ClaimNum=claim.ClaimNum) ORDER BY claim.PatNum=@patNum DESC,ClaimNum DESC LIMIT 1");
				return (ToNum(arrayClaim[0]),ToNum(arrayClaim[1]));
			}
			(clickKeys.ClaimNumWaiting,clickKeys.PatNumOfWaiting)=FindClaim("'W'",0);
			if(clickKeys.ClaimNumWaiting==0) {
				(clickKeys.ClaimNumWaiting,clickKeys.PatNumOfWaiting)=FindClaim("'U','H','S'",0);//the kit's next reset undoes it
				using MySqlCommand mySqlCommand=new MySqlCommand("UPDATE claim SET ClaimStatus='W' WHERE ClaimNum=@claimNum",mySqlConnection);
				mySqlCommand.Parameters.AddWithValue("@claimNum",clickKeys.ClaimNumWaiting);
				mySqlCommand.ExecuteNonQuery();
			}
			(clickKeys.ClaimNumSent,clickKeys.PatNumOfSent)=FindClaim("'S'",clickKeys.ClaimNumWaiting);
			if(clickKeys.ClaimNumSent==0) {
				(clickKeys.ClaimNumSent,clickKeys.PatNumOfSent)=FindClaim("'R'",clickKeys.ClaimNumWaiting);
			}
			clickKeys.TaskNum=ToNum(Read("SELECT TaskNum FROM task WHERE TaskStatus<>2 AND TaskListNum>0 ORDER BY TaskNum LIMIT 1")[0]);
			return clickKeys;
		}
	}
}
