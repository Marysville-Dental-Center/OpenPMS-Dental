// The setting under which the program puts a patient on the list of the export of summaries (hiequeue): on in both databases, so that every place that does so is compared. The export
// itself never runs in a run: its hour is half a day away, and its folder is nowhere.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using MySqlConnector;
using OpenPmsDentalBusiness;

namespace ApiTrialTests {
	public static class ExportSetting {
		public const string PATH=@"C:\TrialFolderThatIsNotThere\Export";
		///<summary>Once in a run, so that both databases, and the same one after each reset, have the same time.</summary>
		private static readonly TimeSpan _timeSpanOfDay=GetTimeOfDay(DateTime.Now);

		///<summary>Half a day after the start of the run, in whole minutes: no run takes that long, and the hour of the export has not just been missed either.</summary>
		public static TimeSpan GetTimeOfDay(DateTime dateTimeNow) {
			return TimeSpan.FromMinutes((dateTimeNow.Hour*60+dateTimeNow.Minute+720)%1440);
		}

		///<summary>After every reset, and again where the row is still there.</summary>
		public static void Prepare(TrialDatabaseAddress trialDatabaseAddress) {
			TrialGuard.CheckDatabase(trialDatabaseAddress);
			using MySqlConnection mySqlConnection=trialDatabaseAddress.Open();
			using MySqlCommand mySqlCommand=new MySqlCommand("REPLACE INTO hieclinic (HieClinicNum,ClinicNum,SupportedCarrierFlags,PathExportCCD,TimeOfDayExportCCD,IsEnabled) VALUES (1,0,@flags,@path,@time,1)",mySqlConnection);
			mySqlCommand.Parameters.AddWithValue("@flags",(int)HieCarrierFlags.AllCarriers);
			mySqlCommand.Parameters.AddWithValue("@path",PATH);
			mySqlCommand.Parameters.AddWithValue("@time",_timeSpanOfDay.Ticks);
			mySqlCommand.ExecuteNonQuery();
		}
	}
}
