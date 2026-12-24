// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.2, "What a stop leaves", 4): the answers of a card company that the OpenPMS API does not have yet, kept on this computer until it has them, also when
// the program or the computer stops in between. Each is a small file with the transaction's numbers and its amount: no patient, no note, no receipt, no card number and no token. The API knows the
// rest from the start of the transaction.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public static class CardResultsKept {
		private sealed class KeptResult {
			public long CardTransactionNum { get; set; }
			public string Reference { get; set; }="";
			public string Result { get; set; }="";
			public string TransactionID { get; set; }="";
			public decimal? Amount { get; set; }
			public decimal MerchantFee { get; set; }
			public long XWebResponseNum { get; set; }
			public string PaymentStatus { get; set; }="";
		}

		private const string EXTENSION=".json";
		///<summary>Tests only: the folder in place of the user's own.</summary>
		public static string? FolderOverride { get; set; }
		private static readonly object _lock=new object();

		private static string GetFolder() {
			return FolderOverride??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),ProgramNames.LocalAppDataFolderName,"CardResults");
		}

		private static string GetPath(long cardTransactionNum) {
			return Path.Combine(GetFolder(),cardTransactionNum.ToString(CultureInfo.InvariantCulture)+EXTENSION);
		}

		///<summary>Never throws: a disk that refuses the file does not stop the result from being sent.</summary>
		public static void Keep(CardRun cardRun,CardOutcome cardOutcome) {
			KeptResult keptResult=new KeptResult { CardTransactionNum=cardRun.CardTransactionNum,Reference=cardRun.Reference,Result=cardOutcome.Result,TransactionID=cardOutcome.TransactionID,
				Amount=cardOutcome.Amount,MerchantFee=cardOutcome.MerchantFee,XWebResponseNum=cardOutcome.XWebResponseNum,PaymentStatus=cardOutcome.PaymentStatus.ToString() };
			lock(_lock) {
				try {
					Directory.CreateDirectory(GetFolder());
					string path=GetPath(cardRun.CardTransactionNum);
					File.WriteAllText(path+".new",JsonSerializer.Serialize(keptResult));
					File.Move(path+".new",path,overwrite:true);
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					ApiLog.Write("MA-ROUTE-LEDGER: the result of card transaction "+cardRun.CardTransactionNum+" could not be kept on this computer ("+ex.GetType().Name+").");
				}
			}
		}

		public static void Forget(long cardTransactionNum) {
			lock(_lock) {
				try {
					File.Delete(GetPath(cardTransactionNum));
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					ApiLog.Write("MA-ROUTE-LEDGER: the kept result of card transaction "+cardTransactionNum+" could not be removed ("+ex.GetType().Name+"); it is sent again, which changes nothing.");
				}
			}
		}

		///<summary>How many results of this computer the API does not have yet.</summary>
		public static int GetCount() {
			return Read().Count;
		}

		private static List<KeptResult> Read() {
			List<KeptResult> listKeptResults=new List<KeptResult>();
			lock(_lock) {
				if(!Directory.Exists(GetFolder())) {
					return listKeptResults;
				}
				foreach(string path in Directory.GetFiles(GetFolder(),"*"+EXTENSION)) {
					try {
						KeptResult? keptResult=JsonSerializer.Deserialize<KeptResult>(File.ReadAllText(path));
						if(keptResult!=null && keptResult.CardTransactionNum>0) {
							listKeptResults.Add(keptResult);
						}
					}
					catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is JsonException) {
						ApiLog.Write("MA-ROUTE-LEDGER: a kept card result could not be read ("+ex.GetType().Name+"): "+Path.GetFileName(path));
					}
				}
			}
			return listKeptResults.OrderBy(x => x.CardTransactionNum).ToList();
		}

		///<summary>Sends every kept result, before a card is run and when a payment window opens. exceptNum: the transaction of a window that sends its result itself, with the note. Returns how many the
		///API still does not have. Never throws.</summary>
		public static int SendAll(long exceptNum=0) {
			int countLeft=0;
			foreach(KeptResult keptResult in Read().Where(x => x.CardTransactionNum!=exceptNum)) {
				CardOutcome cardOutcome=new CardOutcome(keptResult.Result) { TransactionID=keptResult.TransactionID,Amount=keptResult.Amount,MerchantFee=keptResult.MerchantFee,
					XWebResponseNum=keptResult.XWebResponseNum,PaymentStatus=Enum.TryParse(keptResult.PaymentStatus,out PaymentStatus paymentStatus) ? paymentStatus : PaymentStatus.None };
				if(CardTransactionCalls.TrySendKept(keptResult.CardTransactionNum,keptResult.Reference,cardOutcome)) {
					Forget(keptResult.CardTransactionNum);
				}
				else {
					countLeft++;
				}
			}
			return countLeft;
		}
	}
}
