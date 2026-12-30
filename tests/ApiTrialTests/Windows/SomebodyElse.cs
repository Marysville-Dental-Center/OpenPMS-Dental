// Somebody else changes a record between its opening here and its Save (docs/specs/complete-run.md, LOST-CHANGES): the run's own process does it in the kit's database, as the program under test has none.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using MySqlConnector;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using System.Windows.Forms;
using WindowChecksTests;

namespace ApiTrialTests.Windows {
	///<summary>The other person. Named statements only, asked for by a file in the run's folder and answered by another.</summary>
	internal sealed class SomebodyElse:IDisposable {
		public const string WORD="SomebodyElse";
		public const string NOTE="TreatPlanNote",NOTE_STORED="TreatPlanNoteStored",FEE="OrthoFee",FEE_STORED="OrthoFeeStored";
		public const string PAYMENT_BY_NOTE="PaymentByNote",PAYMENT_STORED="PaymentStored",SPLITS_STORED="SplitsStored",ADJUSTMENT_BY_NOTE="AdjustmentByNote",ADJUSTMENT_STORED="AdjustmentStored",AUDIT_NEWEST="AuditNewest",
			AUDIT="Audit";
		private const string FILE_ASK="somebody-else-ask.txt";
		private const string FILE_ANSWER="somebody-else-answer.txt";
		private static readonly Dictionary<string,string> _dictStatements=new Dictionary<string,string>(StringComparer.Ordinal) {
			[NOTE]="UPDATE treatplan SET Note=@value WHERE TreatPlanNum=@num",
			[NOTE_STORED]="SELECT Note FROM treatplan WHERE TreatPlanNum=@num",
			[PAYMENT_BY_NOTE]="SELECT MAX(PayNum) FROM payment WHERE PayNote LIKE CONCAT(@value,'%')",
			[PAYMENT_STORED]="SELECT CONCAT('amount ',PayAmt,', type ',PayType,', patient ',PatNum,', on ',PayDate,', note ',PayNote) FROM payment WHERE PayNum=@num",
			[SPLITS_STORED]="SELECT CONCAT(COUNT(*),' splits, together ',IFNULL(ROUND(SUM(SplitAmt),2),0),IFNULL(CONCAT(': ',GROUP_CONCAT(CONCAT(SplitAmt,' of patient ',PatNum,IF(ProcNum=0,'',CONCAT(' for procedure ',ProcNum)),"
				+"IF(AdjNum=0,'',CONCAT(' for adjustment ',AdjNum)),IF(PayPlanNum=0,'',CONCAT(' of plan ',PayPlanNum,', charge ',PayPlanChargeNum)),IF(UnearnedType=0,'',' unearned')) ORDER BY SplitNum SEPARATOR ' / ')),'')) "
				+"FROM paysplit WHERE PayNum=@num",
			[ADJUSTMENT_BY_NOTE]="SELECT MAX(AdjNum) FROM adjustment WHERE AdjNote=@value",
			[ADJUSTMENT_STORED]="SELECT CONCAT('amount ',AdjAmt,', type ',AdjType,', patient ',PatNum,', provider ',ProvNum,', on ',AdjDate,', note ',AdjNote) FROM adjustment WHERE AdjNum=@num",
			[AUDIT_NEWEST]="SELECT MAX(SecurityLogNum) FROM securitylog",
			[AUDIT]="SELECT GROUP_CONCAT(CONCAT(PermType,' of patient ',PatNum,': ',LogText) ORDER BY SecurityLogNum SEPARATOR ' / ') FROM securitylog WHERE SecurityLogNum>@num",
			[FEE]="UPDATE patplan SET OrthoAutoFeeBilledOverride=@value WHERE PatPlanNum=@num",
			[FEE_STORED]="SELECT CONCAT(OrthoAutoFeeBilledOverride,' at position ',Ordinal) FROM patplan WHERE PatPlanNum=@num",
		};
		private readonly TrialDatabaseAddress _trialDatabaseAddress;
		private readonly string _folder;
		private readonly Thread _thread;
		private volatile bool _isDisposed;

		public SomebodyElse(TrialDatabaseAddress trialDatabaseAddress,string folder) {
			_trialDatabaseAddress=trialDatabaseAddress;
			_folder=folder;
			File.Delete(Path.Combine(folder,FILE_ASK));
			File.Delete(Path.Combine(folder,FILE_ANSWER));
			_thread=new Thread(Run) { IsBackground=true };
			_thread.Start();
		}

		private void Run() {
			while(!_isDisposed) {
				Thread.Sleep(50);
				string path=Path.Combine(_folder,FILE_ASK);
				if(!File.Exists(path)) {
					continue;
				}
				string answer;
				try {
					string[] arrayParts=File.ReadAllText(path).Split('\t');
					if(arrayParts.Length!=3) {
						continue;//still being written
					}
					using MySqlConnection mySqlConnection=_trialDatabaseAddress.Open();
					using MySqlCommand mySqlCommand=new MySqlCommand(_dictStatements[arrayParts[0]],mySqlConnection);
					mySqlCommand.Parameters.AddWithValue("@num",long.Parse(arrayParts[1],CultureInfo.InvariantCulture));
					mySqlCommand.Parameters.AddWithValue("@value",arrayParts[2]);
					answer=Convert.ToString(mySqlCommand.ExecuteScalar(),CultureInfo.InvariantCulture)??"";
				}
				catch(IOException) {
					continue;
				}
				catch(Exception ex) when(ex is MySqlException || ex is KeyNotFoundException || ex is FormatException) {
					answer="could not: "+ex.GetType().Name;
				}
				File.Delete(path);
				File.WriteAllText(Path.Combine(_folder,FILE_ANSWER+".new"),answer);
				File.Move(Path.Combine(_folder,FILE_ANSWER+".new"),Path.Combine(_folder,FILE_ANSWER),overwrite:true);
			}
		}

		///<summary>In the process of the program under test.</summary>
		public static string Ask(string folder,string name,long num,string value="") {
			string pathAnswer=Path.Combine(folder,FILE_ANSWER);
			File.Delete(pathAnswer);
			File.WriteAllText(Path.Combine(folder,FILE_ASK+".new"),name+"\t"+num.ToString(CultureInfo.InvariantCulture)+"\t"+value);
			File.Move(Path.Combine(folder,FILE_ASK+".new"),Path.Combine(folder,FILE_ASK),overwrite:true);
			for(int i=0;i<200;i++) {
				Thread.Sleep(50);
				if(File.Exists(pathAnswer)) {
					try {
						return File.ReadAllText(pathAnswer);
					}
					catch(IOException) {//just being moved there
					}
				}
			}
			return "no answer";
		}

		public void Dispose() {
			_isDisposed=true;
			_thread.Join(2000);
		}
	}
}
