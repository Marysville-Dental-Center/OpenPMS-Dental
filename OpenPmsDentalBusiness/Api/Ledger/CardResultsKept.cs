// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.2, "What a stop leaves", 4): the answers of a card company that the OpenPMS API does not have yet, kept on this computer until it has them, also when
// the program or the computer stops in between. Each is a small file, protected by Windows for the Windows user: the transaction's numbers, its amount, the payment's note and the receipt, both
// without card data (CardNote.WithoutCardData). Never a token, a whole card number or a patient: the API knows the patient from the start of the transaction. The card that was to be saved can't be
// kept, only that there was one. When Windows can't protect the file, it holds the numbers and the amount alone, as those of the first builds do.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.Ledger {
	///<summary>A kept result that the API has now, and what is missing with it: staff are told.</summary>
	public sealed class KeptResultSent {
		public CardTransaction Recorded { get; }
		///<summary>False when the payment has no note and no receipt.</summary>
		public bool HasTexts { get; }

		public KeptResultSent(CardTransaction recorded,bool hasTexts) {
			Recorded=recorded;
			HasTexts=hasTexts;
		}
	}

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
			///<summary>Null in a file that is not protected.</summary>
			public string? PayNote { get; set; }
			public string? Receipt { get; set; }
			///<summary>A card was to be saved with it. Its token is never kept, so the card has to be added again.</summary>
			public bool IsCardToSave { get; set; }
		}

		private const string EXTENSION=".json";
		private const long BYTES_MAX=1024*1024;
		private static readonly byte[] _arrayEntropy=Encoding.ASCII.GetBytes("Open PMS - Dental card results kept, v1");
		///<summary>Tests only: the folder in place of the user's own.</summary>
		public static string? FolderOverride { get; set; }
		///<summary>Tests only: in place of Windows' protection.</summary>
		public static Func<byte[],byte[]>? FuncProtectOverride { get; set; }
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
				Amount=cardOutcome.Amount,MerchantFee=cardOutcome.MerchantFee,XWebResponseNum=cardOutcome.XWebResponseNum,PaymentStatus=cardOutcome.PaymentStatus.ToString(),
				PayNote=cardOutcome.PayNote,Receipt=cardOutcome.Receipt,IsCardToSave=cardOutcome.CardToSave!=null };
			lock(_lock) {
				try {
					Directory.CreateDirectory(GetFolder());
					string path=GetPath(cardRun.CardTransactionNum);
					File.WriteAllBytes(path+".new",ToBytes(keptResult));
					File.Move(path+".new",path,overwrite:true);
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					ApiLog.Write("MA-ROUTE-LEDGER: the result of card transaction "+cardRun.CardTransactionNum+" could not be kept on this computer ("+ex.GetType().Name+").");
				}
			}
		}

		private static byte[] ToBytes(KeptResult keptResult) {
			try {
				byte[] arrayBytes=JsonSerializer.SerializeToUtf8Bytes(keptResult);
				return FuncProtectOverride!=null ? FuncProtectOverride(arrayBytes) : ProtectedData.Protect(arrayBytes,_arrayEntropy,DataProtectionScope.CurrentUser);
			}
			catch(CryptographicException ex) {
				ApiLog.Write("MA-ROUTE-LEDGER: the result of card transaction "+keptResult.CardTransactionNum+" is kept without its note and receipt: Windows could not protect them ("+ex.GetType().Name+").");
				keptResult.PayNote=null;
				keptResult.Receipt=null;
				return JsonSerializer.SerializeToUtf8Bytes(keptResult);
			}
		}

		private static KeptResult? FromBytes(byte[] arrayBytes) {
			if(arrayBytes.Length>0 && arrayBytes[0]==(byte)'{') {//not protected: numbers and the amount
				return JsonSerializer.Deserialize<KeptResult>(arrayBytes);
			}
			return JsonSerializer.Deserialize<KeptResult>(ProtectedData.Unprotect(arrayBytes,_arrayEntropy,DataProtectionScope.CurrentUser));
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
						KeptResult? keptResult=new FileInfo(path).Length>BYTES_MAX ? null : FromBytes(File.ReadAllBytes(path));
						if(keptResult!=null && keptResult.CardTransactionNum>0) {
							listKeptResults.Add(keptResult);
						}
					}
					catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is JsonException || ex is CryptographicException) {
						ApiLog.Write("MA-ROUTE-LEDGER: a kept card result could not be read ("+ex.GetType().Name+"): "+Path.GetFileName(path));
					}
				}
			}
			return listKeptResults.OrderBy(x => x.CardTransactionNum).ToList();
		}

		///<summary>Sends every kept result, before a card is run and when a payment window opens, with the values of the first try. listToTell gets those whose card could not be saved. Returns how many
		///the API still does not have. Never throws.</summary>
		public static int SendAll(List<KeptResultSent>? listToTell=null) {
			return Send(Read(),listToTell);
		}

		///<summary>The kept result of one transaction.</summary>
		internal static void SendOne(long cardTransactionNum) {
			Send(Read().FindAll(x => x.CardTransactionNum==cardTransactionNum),null);
		}

		private static int Send(List<KeptResult> listKeptResults,List<KeptResultSent>? listToTell) {
			int countLeft=0;
			foreach(KeptResult keptResult in listKeptResults) {
				CardOutcome cardOutcome=new CardOutcome(keptResult.Result) { TransactionID=keptResult.TransactionID,Amount=keptResult.Amount,MerchantFee=keptResult.MerchantFee,
					XWebResponseNum=keptResult.XWebResponseNum,PaymentStatus=Enum.TryParse(keptResult.PaymentStatus,out PaymentStatus paymentStatus) ? paymentStatus : PaymentStatus.None,
					PayNote=keptResult.PayNote??"",Receipt=keptResult.Receipt??"" };
				if(CardTransactionCalls.TrySendKept(keptResult.CardTransactionNum,keptResult.Reference,cardOutcome,out CardTransaction? recorded)) {
					Forget(keptResult.CardTransactionNum);
					if(keptResult.IsCardToSave && keptResult.Result==CardOutcome.Approved && recorded!=null && recorded.IsCardSaved!=true) {
						listToTell?.Add(new KeptResultSent(recorded,keptResult.PayNote!=null));
					}
				}
				else {
					countLeft++;
				}
			}
			return countLeft;
		}
	}
}
