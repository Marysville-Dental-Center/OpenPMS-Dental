// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.2, "What a stop leaves", 4): the answers of a card company that the OpenPMS API does not have yet, kept on this computer until it has them, also when
// the program or the computer stops in between. Each is a small file, protected by Windows for the Windows user: the transaction's numbers, its amount, the payment's note, the receipt and the notes of
// a refund's adjustments, without card data (CardNote.WithoutCardData). Never a token or a whole card number. The card that was to be saved can't be kept, only that there was one. When Windows can't
// protect the file, it holds the numbers and the amount alone, as those of the first builds do. A result is only sent for the practice's database it was made with; one that the API refuses for good is
// no longer sent, and staff are told.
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
using System.Text.Json.Serialization;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalBusiness.Api.Ledger {
	///<summary>A kept result that the API has now, and what is missing with it: staff are told.</summary>
	public sealed class KeptResultSent {
		public CardTransaction Recorded { get; }
		///<summary>False when the payment has no note and no receipt.</summary>
		public bool HasTexts { get; }
		///<summary>A card was to be saved with it, and is not.</summary>
		public bool IsCardMissing { get; }

		public KeptResultSent(CardTransaction recorded,bool hasTexts,bool isCardMissing) {
			Recorded=recorded;
			HasTexts=hasTexts;
			IsCardMissing=isCardMissing;
		}
	}

	///<summary>An approval that the API refused for good: staff are told once, with what they need to enter it by hand.</summary>
	public sealed class KeptResultRefused {
		public string Kind { get; internal set; }="";
		public string Source { get; internal set; }="";
		public decimal? Amount { get; internal set; }
		///<summary>The card company's number, else ours.</summary>
		public string Number { get; internal set; }="";
		public DateTime DateTimeAnswered { get; internal set; }
		///<summary>0 when it is not known.</summary>
		public long PatNum { get; internal set; }
		public string Reason { get; internal set; }="";
	}

	///<summary>An answer that this computer keeps, for the window Card Transactions.</summary>
	public sealed class KeptCardResult {
		public long CardTransactionNum { get; internal set; }
		public string Kind { get; internal set; }="";
		public string Source { get; internal set; }="";
		public string Result { get; internal set; }="";
		public decimal? Amount { get; internal set; }
		///<summary>The card company's number, else ours.</summary>
		public string Number { get; internal set; }="";
		public DateTime DateTimeAnswered { get; internal set; }
		///<summary>0 when it is not known.</summary>
		public long PatNum { get; internal set; }
		///<summary>The API refused it for good, for this reason: it is not sent by itself any more.</summary>
		public bool IsRefused { get; internal set; }
		public string Reason { get; internal set; }="";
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
			///<summary>The database it is for. "" in a file of the first builds.</summary>
			public string Practice { get; set; }="";
			public string Kind { get; set; }="";
			public string Source { get; set; }="";
			public DateTime DateTimeAnswered { get; set; }
			///<summary>A card was to be saved with it. Its token is never kept, so the card has to be added again.</summary>
			public bool IsCardToSave { get; set; }
			///<summary>The API refused it for good: it is not sent by itself any more.</summary>
			public bool IsRefused { get; set; }
			///<summary>The API's words, which have no name.</summary>
			public string Reason { get; set; }="";
			//Null in a file that is not protected.
			public string? PayNote { get; set; }
			public string? Receipt { get; set; }
			public List<string>? AdjustmentNotes { get; set; }
			public long? PatNum { get; set; }
			[JsonIgnore]
			public string Path { get; set; }="";
		}

		private const string EXTENSION=".json";
		private const long BYTES_MAX=1024*1024;
		private static readonly byte[] _arrayEntropy=Encoding.ASCII.GetBytes("Open PMS - Dental card results kept, v1");
		private static readonly JsonSerializerOptions _jsonSerializerOptions=new JsonSerializerOptions { DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull };
		///<summary>Tests only: the folder in place of the user's own.</summary>
		public static string? FolderOverride { get; set; }
		///<summary>Tests only: in place of Windows' protection.</summary>
		public static Func<byte[],byte[]>? FuncProtectOverride { get; set; }
		///<summary>Tests only: the database in place of the one the program works with.</summary>
		public static string? PracticeOverride { get; set; }
		private static readonly object _lock=new object();

		private static string GetFolder() {
			return FolderOverride??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),ProgramNames.LocalAppDataFolderName,"CardResults");
		}

		private static string GetPractice() {
			return PracticeOverride??DataConnection.GetServerName()+"/"+DataConnection.GetDatabaseName();
		}

		///<summary>Two databases may have the same number: the name says whose it is.</summary>
		private static string GetPath(long cardTransactionNum) {
			string practice=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(GetPractice().ToLowerInvariant()))).Substring(0,12);
			return Path.Combine(GetFolder(),cardTransactionNum.ToString(CultureInfo.InvariantCulture)+"-"+practice+EXTENSION);
		}

		///<summary>Never throws: a disk that refuses the file does not stop the result from being sent.</summary>
		public static void Keep(CardRun cardRun,CardOutcome cardOutcome) {
			Write(new KeptResult { CardTransactionNum=cardRun.CardTransactionNum,Reference=cardRun.Reference,Result=cardOutcome.Result,TransactionID=cardOutcome.TransactionID,
				Amount=cardOutcome.Amount,MerchantFee=cardOutcome.MerchantFee,XWebResponseNum=cardOutcome.XWebResponseNum,PaymentStatus=cardOutcome.PaymentStatus.ToString(),
				Practice=GetPractice(),Kind=cardRun.Start.Kind,Source=cardRun.Start.Source.ToString(),DateTimeAnswered=DateTime.Now,PatNum=cardRun.Start.PatNum,
				PayNote=cardOutcome.PayNote,Receipt=cardOutcome.Receipt,IsCardToSave=cardOutcome.CardToSave!=null,AdjustmentNotes=cardOutcome.AdjustmentNotes,
				Path=GetPath(cardRun.CardTransactionNum) });
		}

		private static void Write(KeptResult keptResult) {
			lock(_lock) {
				try {
					Directory.CreateDirectory(GetFolder());
					File.WriteAllBytes(keptResult.Path+".new",ToBytes(keptResult));
					File.Move(keptResult.Path+".new",keptResult.Path,overwrite:true);
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					ApiLog.Write("MA-ROUTE-LEDGER: the result of card transaction "+keptResult.CardTransactionNum+" could not be kept on this computer ("+ex.GetType().Name+").");
				}
			}
		}

		private static byte[] ToBytes(KeptResult keptResult) {
			try {
				byte[] arrayBytes=JsonSerializer.SerializeToUtf8Bytes(keptResult,_jsonSerializerOptions);
				return FuncProtectOverride!=null ? FuncProtectOverride(arrayBytes) : ProtectedData.Protect(arrayBytes,_arrayEntropy,DataProtectionScope.CurrentUser);
			}
			catch(CryptographicException ex) {
				ApiLog.Write("MA-ROUTE-LEDGER: the result of card transaction "+keptResult.CardTransactionNum+" is kept without its note and receipt: Windows could not protect them ("+ex.GetType().Name+").");
				keptResult.PayNote=null;
				keptResult.Receipt=null;
				keptResult.AdjustmentNotes=null;
				keptResult.PatNum=null;
				return JsonSerializer.SerializeToUtf8Bytes(keptResult,_jsonSerializerOptions);
			}
		}

		private static KeptResult? FromBytes(byte[] arrayBytes) {
			if(arrayBytes.Length>0 && arrayBytes[0]==(byte)'{') {//not protected: numbers and the amount
				return JsonSerializer.Deserialize<KeptResult>(arrayBytes);
			}
			return JsonSerializer.Deserialize<KeptResult>(ProtectedData.Unprotect(arrayBytes,_arrayEntropy,DataProtectionScope.CurrentUser));
		}

		public static void Forget(long cardTransactionNum) {
			foreach(KeptResult keptResult in Read().Where(x => x.CardTransactionNum==cardTransactionNum)) {
				Delete(keptResult);
			}
		}

		private static void Delete(KeptResult keptResult) {
			lock(_lock) {
				try {
					File.Delete(keptResult.Path);
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					ApiLog.Write("MA-ROUTE-LEDGER: the kept result of card transaction "+keptResult.CardTransactionNum+" could not be removed ("+ex.GetType().Name+"); it is sent again, which changes "
						+"nothing.");
				}
			}
		}

		///<summary>How many results of this computer the API does not have, for the database the program works with; those it refused too.</summary>
		public static int GetCount() {
			return Read().Count;
		}

		///<summary>When each answer came that this Windows user has here for the database the program works with: what GetKept has, and those that can't be read any more (Windows can't take their protection away after
		///some resets of a password), which count by the time of their file: somebody has to know of them.</summary>
		public static List<DateTime> GetTimesKept() {
			List<DateTime> listTimes=new List<DateTime>();
			listTimes.AddRange(Read(listTimes).ConvertAll(x => x.DateTimeAnswered));
			return listTimes;
		}

		///<summary>By its name (GetPath) a file is of this database; one of the first builds has the number alone.</summary>
		private static bool IsNameOfPractice(string path) {
			string name=Path.GetFileNameWithoutExtension(path);
			int index=name.IndexOf('-');
			return index<0 || name.Substring(index)==Path.GetFileNameWithoutExtension(GetPath(0)).Substring(1);
		}

		private static DateTime GetTimeWritten(string path) {
			try {
				return File.GetLastWriteTime(path);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return DateTime.MinValue;
			}
		}

		///<summary>Those of the database the program works with; listTimesNotRead gets the times of those that can't be read; a file of the first builds doesn't say and counts as its.</summary>
		private static List<KeptResult> Read(List<DateTime>? listTimesNotRead=null) {
			List<KeptResult> listKeptResults=new List<KeptResult>();
			string practice=GetPractice();
			lock(_lock) {
				if(!Directory.Exists(GetFolder())) {
					return listKeptResults;
				}
				foreach(string path in Directory.GetFiles(GetFolder(),"*"+EXTENSION)) {
					try {
						KeptResult? keptResult=new FileInfo(path).Length>BYTES_MAX ? null : FromBytes(File.ReadAllBytes(path));
						if(keptResult!=null && keptResult.CardTransactionNum>0 && (keptResult.Practice=="" || string.Equals(keptResult.Practice,practice,StringComparison.OrdinalIgnoreCase))) {
							keptResult.Path=path;
							listKeptResults.Add(keptResult);
						}
					}
					catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is JsonException || ex is CryptographicException) {
						ApiLog.Write("MA-ROUTE-LEDGER: a kept card result could not be read ("+ex.GetType().Name+"): "+Path.GetFileName(path));
						if(IsNameOfPractice(path)) {
							listTimesNotRead?.Add(GetTimeWritten(path));
						}
					}
				}
			}
			return listKeptResults.OrderBy(x => x.CardTransactionNum).ToList();
		}

		///<summary>Refused for good: the API doesn't know the transaction, or takes no such request. Everything else may be taken later, or from another user.</summary>
		public static bool IsRefusedForGood(ApiException apiException) {
			return apiException.Status==400 || apiException.Status==404 || apiException.Status==422;
		}

		///<summary>Marks the kept result as refused for good, so that it is not sent by itself any more. Returns what staff have to know; null for a result that moved no money, which is thrown away, and
		///when nothing is kept.</summary>
		internal static KeptResultRefused? MarkRefused(long cardTransactionNum,string reason) {
			KeptResult? keptResult=Read().Find(x => x.CardTransactionNum==cardTransactionNum);
			return keptResult==null ? null : MarkRefused(keptResult,reason);
		}

		private static KeptResultRefused? MarkRefused(KeptResult keptResult,string reason) {
			if(keptResult.Result!=CardOutcome.Approved) {
				Delete(keptResult);
				return null;
			}
			KeptResultRefused keptResultRefused=new KeptResultRefused { Kind=keptResult.Kind,Source=keptResult.Source,Amount=keptResult.Amount,
				Number=keptResult.TransactionID=="" ? keptResult.Reference : keptResult.TransactionID,DateTimeAnswered=keptResult.DateTimeAnswered,PatNum=keptResult.PatNum??0,Reason=reason };
			keptResult.IsRefused=true;
			keptResult.Reason=reason;
			Write(keptResult);
			return keptResultRefused;
		}

		///<summary>Every answer of this computer that the API doesn't have, those it refused too.</summary>
		public static List<KeptCardResult> GetKept() {
			return Read().ConvertAll(x => new KeptCardResult { CardTransactionNum=x.CardTransactionNum,Kind=x.Kind,Source=x.Source,Result=x.Result,Amount=x.Amount,
				Number=x.TransactionID=="" ? x.Reference : x.TransactionID,DateTimeAnswered=x.DateTimeAnswered,PatNum=x.PatNum??0,IsRefused=x.IsRefused,Reason=x.Reason });
		}

		///<summary>Sends one that the API refused for good once more, because a person asked for it. Null when the API has it now; else as it is kept.</summary>
		public static KeptCardResult? SendAgain(long cardTransactionNum) {
			List<KeptResult> listKeptResults=Read().FindAll(x => x.CardTransactionNum==cardTransactionNum);
			listKeptResults.ForEach(x => x.IsRefused=false);
			foreach(KeptResult keptResult in listKeptResults) {
				Write(keptResult);
			}
			Send(listKeptResults,null,null);
			return GetKept().Find(x => x.CardTransactionNum==cardTransactionNum);
		}

		///<summary>Throws one away that the API refused for good: somebody has entered it by hand. The audit trail has it.</summary>
		public static void Remove(long cardTransactionNum) {
			KeptResult? keptResult=Read().Find(x => x.CardTransactionNum==cardTransactionNum && x.IsRefused);
			if(keptResult==null) {
				return;
			}
			string number=keptResult.TransactionID=="" ? keptResult.Reference : keptResult.TransactionID;
			SecurityArea.AuditTrailLines.Enter(new ApiAuditLine { Kind="CardResultRemoved",CardTransactionNum=cardTransactionNum,
				Reference=SecurityArea.AuditTrailLines.ToReference(number),Amount=(decimal?)keptResult.Amount },
				() => SecurityLogs.MakeLogEntry(EnumPermType.PaymentCreate,keptResult.PatNum??0,RecordReferenceText.Of(RecordKind.CardTransaction,cardTransactionNum)+": the card company's answer was taken off computer "
					+ODEnvironment.MachineName+" as entered by hand. "+keptResult.Source+", number "+number
					+(keptResult.Amount==null ? "" : ", "+keptResult.Amount.Value.ToString("0.00",CultureInfo.InvariantCulture))+"."));
			Delete(keptResult);
		}

		///<summary>An answer this young may be on its way from the window that got it.</summary>
		private static readonly TimeSpan _ageOwn=TimeSpan.FromMinutes(2);

		///<summary>Sends those that wait, on a thread of its own, at sign-in and every few minutes. Not the newest: the window that got the answer is sending it.</summary>
		public static int SendWaiting(List<KeptResultSent> listToTell,List<KeptResultRefused> listRefused,DateTime dateTimeNow) {
			return Send(Read().FindAll(x => !x.IsRefused && x.DateTimeAnswered<=dateTimeNow-_ageOwn),listToTell,listRefused);
		}

		///<summary>Sends every kept result but the refused ones, before a card is run and when a payment window opens, with the values of the first try. listToTell gets those whose card could not be
		///saved and those of which a part became a prepayment, listRefused those the API refused for good now. Returns how many the API still does not have. Never throws.</summary>
		public static int SendAll(List<KeptResultSent>? listToTell=null,List<KeptResultRefused>? listRefused=null) {
			return Send(Read(),listToTell,listRefused);
		}

		///<summary>The kept result of one transaction.</summary>
		internal static void SendOne(long cardTransactionNum) {
			Send(Read().FindAll(x => x.CardTransactionNum==cardTransactionNum),null,null);
		}

		private static int Send(List<KeptResult> listKeptResults,List<KeptResultSent>? listToTell,List<KeptResultRefused>? listRefused) {
			int countLeft=0;
			foreach(KeptResult keptResult in listKeptResults) {
				if(keptResult.IsRefused) {
					countLeft++;
					continue;
				}
				CardOutcome cardOutcome=new CardOutcome(keptResult.Result) { TransactionID=keptResult.TransactionID,Amount=keptResult.Amount,MerchantFee=keptResult.MerchantFee,
					XWebResponseNum=keptResult.XWebResponseNum,PaymentStatus=Enum.TryParse(keptResult.PaymentStatus,out PaymentStatus paymentStatus) ? paymentStatus : PaymentStatus.None,
					PayNote=keptResult.PayNote??"",Receipt=keptResult.Receipt??"",AdjustmentNotes=keptResult.AdjustmentNotes??new List<string>() };
				if(CardTransactionCalls.TrySendKept(keptResult.CardTransactionNum,keptResult.Reference,cardOutcome,out CardTransaction? recorded,out ApiException? exception)) {
					Delete(keptResult);
					bool isCardMissing=keptResult.IsCardToSave && recorded!=null && recorded.IsCardSaved!=true;
					if(isCardMissing || recorded?.UnallocatedSplits?.Count>0) {
						listToTell?.Add(new KeptResultSent(recorded!,keptResult.PayNote!=null,isCardMissing));
					}
					continue;
				}
				if(exception!=null && IsRefusedForGood(exception)) {
					KeptResultRefused? keptResultRefused=MarkRefused(keptResult,LedgerCalls.GetUserText(exception));
					if(keptResultRefused==null) {
						continue;//no money moved: thrown away
					}
					listRefused?.Add(keptResultRefused);
				}
				countLeft++;
			}
			return countLeft;
		}
	}
}
