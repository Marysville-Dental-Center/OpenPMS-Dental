// Card numbers typed into a note, and what is left of them (docs/specs/api-ledger.md, section 9, number 77). The program's own masking (CardNumberMaskTests) and the fork step for older notes
// (CardNotesStepTests) are held to the same cases, which the OpenPMS API has too. The card networks' published test numbers and telephone numbers of the 555-01xx kind only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.VendorDirect.GlobalPayments;

namespace CardNumberTests {
	///<summary>Texts with card numbers, and texts that only look like it.</summary>
	public static class CardNumberCases {
		///<summary>What was typed, and what is stored.</summary>
		public static readonly (string Typed,string Stored)[] ArrayMasked={
			("4111-1111-1111-1111","XXXX-XXXX-XXXX-1111"),
			("A4111111111111111Z","AXXXXXXXXXXXX1111Z"),
			("4111 1111 1111 1111 0530","XXXX XXXX XXXX 1111 0530"),
			("4111 1111 1111 1111 05 30 123","XXXX XXXX XXXX 1111 05 30 ***"),
			("4111-1111-1111-1111-0530-123","XXXX-XXXX-XXXX-1111-0530-***"),
			("12 4111111111111111","12 XXXXXXXXXXXX1111"),
			("X4111 1111 1111 1111","XXXXX XXXX XXXX 1111"),//fewer X's than a masked number has
			("MAX4111-1111-1111-1111","MAXXXXX-XXXX-XXXX-1111"),
			("0530 4111 1111 1111 1111","0530 XXXX XXXX XXXX 1111"),
			("41111111111111110530","XXXXXXXXXXXX11110530"),
			("41111111111111110530123","XXXXXXXXXXXX11110530***"),
			("4111111111111111052030123","XXXXXXXXXXXX1111052030***"),
			("4111111111111111 0530 123 98660","XXXXXXXXXXXX1111 0530 *** 98660"),
			("378282246310005 0530 1234","XXXXXXXXXXX0005 0530 ****"),
			("3782 822463 10005 5678","XXXX XXXXXX X0005 ****"),
			("3056 930902 5904 0530","XXXX XXXXXX 5904 0530"),
			("4111 1111 1111 1111 5555 5555 5555 4444","XXXX XXXX XXXX 1111 XXXX XXXX XXXX 4444"),
			("card 4111111111111111, CVV: 123","card XXXXXXXXXXXX1111, CVV: ***"),
			("cvv2 123, 4111111111111111","cvv2 ***, XXXXXXXXXXXX1111"),
			("4111111111111111 exp 0530 Security Code #1234","XXXXXXXXXXXX1111 exp 0530 Security Code #****"),
			("4111111111111111 cvc123 cid 456","XXXXXXXXXXXX1111 cvc*** cid ***"),
			//16 digits before 19: the three behind them are a code; where 19 are right as well, so is a code behind those.
			("4111111111111111123","XXXXXXXXXXXX1111***"),
			("4111111111111111011","XXXXXXXXXXXX1111***"),
			("4111111111111111011 456","XXXXXXXXXXXX1111*** ***"),
			("4111 1111 1111 1111 011 456","XXXX XXXX XXXX 1111 *** ***"),
			//The expiration as a card has it, with a slash.
			("4111 1111 1111 1111 05/30 123","XXXX XXXX XXXX 1111 05/30 ***"),
			("4111111111111111 5/2030 123 ok","XXXXXXXXXXXX1111 5/2030 *** ok"),
			("4111-1111-1111-1111 - 05/2030-123","XXXX-XXXX-XXXX-1111 - 05/2030-***"),
			("378282246310005 05/30 1234","XXXXXXXXXXX0005 05/30 ****"),
			("3056 930902 5904 12/27 123 98660","XXXX XXXXXX 5904 12/27 *** 98660"),
			("4111111111111111011 05/30 456","XXXXXXXXXXXX1111*** 05/30 ***"),
			("6200000000000000000 05/30 123","XXXXXXXXXXXXXXX0000 05/30 ***"),
			//Only a point says that the digits are an amount, whichever way the expiration is written.
			("4111 1111 1111 1111 05/30 123:45","XXXX XXXX XXXX 1111 05/30 ***:45"),
			("4111 1111 1111 1111 05/30 123,45","XXXX XXXX XXXX 1111 05/30 ***,45"),
			("4111 1111 1111 1111 0530 123:45","XXXX XXXX XXXX 1111 0530 ***:45"),
			("4111111111111111 05/30 123, 5555 5555 5555 4444 06/31 456","XXXXXXXXXXXX1111 05/30 ***, XXXX XXXX XXXX 4444 06/31 ***"),
			//The card only.
			("4111111111111111 05/30","XXXXXXXXXXXX1111 05/30"),
			("4111111111111111 05/30 1234","XXXXXXXXXXXX1111 05/30 1234"),
			("4111111111111111 05/30 123.45","XXXXXXXXXXXX1111 05/30 123.45"),
			("4111111111111111 05/30 425-555-0123","XXXXXXXXXXXX1111 05/30 425-555-0123"),
			("4111111111111111 05/30/2026 123","XXXXXXXXXXXX1111 05/30/2026 123"),
			("4111111111111111 13/30 123","XXXXXXXXXXXX1111 13/30 123"),
			("378282246310005 0530","XXXXXXXXXXX0005 0530"),
			("4111111111111111 360-555-0123","XXXXXXXXXXXX1111 360-555-0123"),
			("4111111111111111 123.45","XXXXXXXXXXXX1111 123.45"),
			("4111111111111111, 123","XXXXXXXXXXXX1111, 123"),
			("4111111111111111 acid 123","XXXXXXXXXXXX1111 acid 123"),
			//The other companies, over lines.
			("Paid by phone\r\n5555555555554444\r\nthen 2223003122003222","Paid by phone\r\nXXXXXXXXXXXX4444\r\nthen XXXXXXXXXXXX3222"),
			("6011111111111117 / 3530111333300000 / 30569309025904","XXXXXXXXXXXX1117 / XXXXXXXXXXXX0000 / XXXXXXXXXX5904"),
			("6200000000000000000","XXXXXXXXXXXXXXX0000"),
		};

		///<summary>Nothing changes: no card, or none that can be told from another number.</summary>
		public static readonly string[] ArrayKept={
			"","Paid at the desk.","360-555-0123","ref 4111111111111112","XXXXXXXXXXXX1234","cvv 123","security code: 1234","0530 123","4111 1111 1111 1112 0530 123","4111111111111112 05/30 123",
			"425-555-0123 425-555-0145","425 555 0123 425 555 0145 425 555 0167","4255550123 4255550145","5125550123 5555550145 5595550167","3605550123 3785550145","12-24-2026 10-15 360-555-0123",
			"claim 20261224001 W123456780","(425) 555-0123 425-555-0145","425 555 0123 425.555.0145","12-24-26 425-555-0123","425-555-0123 12-24-26","425-555-0123 12-24-2026",
			"425-555-0123 x1234 425-555-0145","425-555-0123 1234 425-555-0145","900-45-6789 12-24-2026",
			"claim 20261224010003","claim 90000000000001","trace 20261224000000008","trace 90000000000000001",//14 and 17 digits whose check digit is right
			"XXXXXXXXXXXX4111 1111 1111 1111","41111111111111117","41111111111111119999","4111 1111 1111 11110530","4222222222222",//glued to it is what no card has behind it; Visa's old 13 digits
		};

		///<summary>Every case, a kept one with itself.</summary>
		public static List<(string Typed,string Stored)> GetAll() {
			return ArrayMasked.Concat(ArrayKept.Select(x => (x,x))).ToList();
		}

		///<summary>What staff type side by side, the same at every run: two telephone numbers in all ways of writing, dates before and after one, one with an extension, a Social Security number beside
		///a date. None of them is a card.</summary>
		public static List<string> GetRandomKept(int count) {
			Random random=new Random(20261224);
			string pick(params string[] arrayFormats) => arrayFormats[random.Next(arrayFormats.Length)];
			string phone() => string.Format(pick("{0}-{1}-{2:0000}","{0}{1}{2:0000}","({0}) {1}-{2:0000}","{0} {1} {2:0000}","{0}.{1}.{2:0000}","1-{0}-{1}-{2:0000}"),random.Next(200,1000),random.Next(200,1000),
				random.Next(10000));
			string date() => new DateTime(2015,1,1).AddDays(random.Next(6000)).ToString(pick("MM-dd-yy","MM-dd-yyyy","M-d-yyyy","yyyy-MM-dd","MMddyyyy","MMddyy","MM dd yy"),
				System.Globalization.CultureInfo.InvariantCulture);
			string between() => pick(" ","  ","-"," - ");
			List<string> listTexts=new List<string>();
			for(int i=0;i<count;i++) {
				listTexts.Add((i%6) switch {
					0 => phone()+between()+phone(),
					1 => date()+between()+phone(),
					2 => phone()+between()+date(),
					3 => phone()+" "+random.Next(10,10000)+between()+phone(),
					4 => date()+between()+date()+between()+phone(),
					_ => "9"+random.Next(100).ToString("00")+"-"+random.Next(1,100).ToString("00")+"-"+random.Next(1,10000).ToString("0000")+between()+date(),
				});
			}
			return listTexts;
		}

		///<summary>Notes with random cards, codes, expirations and other numbers in every order, the same at every run: the step and the program must agree on each.</summary>
		public static List<string> GetRandomMixed(int count) {
			Random random=new Random(20261224);
			string digits(int length) => string.Concat(Enumerable.Range(0,length).Select(x => (char)('0'+random.Next(10))));
			string[] arrayStarts={ "4:16","4:19","51:16","2221:16","2720:16","2721:16","34:15","37:15","300:14","306:14","36:14","6011:16","65:19","62:19","62:17","3589:16","3590:16" };
			string card() {
				string[] arrayStart=arrayStarts[random.Next(arrayStarts.Length)].Split(':');
				int length=int.Parse(arrayStart[1]);
				string number=arrayStart[0]+digits(length-1-arrayStart[0].Length);
				number+=Enumerable.Range(0,10).First(x => IsCheckDigitRight(number+x)).ToString();
				int[] arrayGroups=length switch { 14 => new[] { 4,6,4 },15 => new[] { 4,6,5 },19 => new[] { 4,4,4,4,3 },_ => new[] { 4,4,4,length-12 } };
				if(random.Next(2)==0) {
					return number;
				}
				string grouped="";
				int first=0;
				foreach(int group in arrayGroups) {
					grouped+=(grouped=="" ? "" : new[] { " ","-","  "," - " }[random.Next(4)])+number.Substring(first,group);
					first+=group;
				}
				return grouped;
			}
			string piece() => random.Next(17) switch {
				0 => "0530",1 => "052030",2 => "05 30",3 => digits(3),4 => digits(4),5 => "98660",6 => "25.00",7 => "cvv 123",8 => "CID: 1234 ",9 => "\r\n",10 => "425-555-0123",11 => "05/30",12 => "5/2030",_ => card(),
			};
			string[] arrayBetween={ ""," ","-"," ","  ","    "," - ",", " };
			return Enumerable.Range(0,count).Select(x => string.Concat(Enumerable.Range(0,random.Next(1,7)).Select(y => piece()+arrayBetween[random.Next(arrayBetween.Length)]))).ToList();
		}

		///<summary>Texts that are hard to read: long, or full of numbers that begin like a card's, each at most 64 KB. Every one but the last ends or begins with one card, "4111 1111 1111 1111", and has no
		///other. CanStepRead: the fork step takes them too, within seconds.</summary>
		public static List<(string Name,string Text,bool CanStepRead)> GetLong() {
			const string CARD="4111 1111 1111 1111";
			Random random=new Random(20261224);
			string receipt=string.Concat(Enumerable.Repeat("Receipt of the practice, thank you. Total 12.00\r\n",1150));
			string noCard() {//the check digit is wrong
				string number="4"+string.Concat(Enumerable.Range(0,14).Select(x => (char)('0'+random.Next(10))));
				return number+Enumerable.Range(0,10).First(x => !IsCheckDigitRight(number+x));
			}
			return new List<(string Name,string Text,bool CanStepRead)> {
				("a receipt of 56 KB, the card at its end",receipt+CARD,true),
				("the card at its beginning",CARD+"\r\n"+receipt,true),
				("thousands of digits and dashes",string.Concat(Enumerable.Repeat("1-",9000))+" , "+CARD,true),
				("5,000 digits in one number",new string('7',5000)+" , "+CARD,true),
				("thousands of spaces",new string(' ',50000)+CARD,true),
				("groups of four digits",string.Join(" ",Enumerable.Repeat("7000",2000))+" , "+CARD,true),
				("5,000 lines NAME=value",string.Concat(Enumerable.Range(1000,5000).Select(x => "N"+x+"=v\r\n"))+CARD,true),
				("200 numbers that begin like a card",string.Join(" , ",Enumerable.Range(0,200).Select(x => noCard()))+" , "+CARD,true),
				("letters beside the digits, not of ASCII",string.Concat(Enumerable.Repeat("\u00dcberweisung f\u00fcr M\u00fcller \u00df ",500))+CARD+"\u00e4",true),
				("a line of 50 KB that a person typed","Note: "+string.Concat(Enumerable.Repeat("Ref Number, ",4000))+CARD,true),
				("3,000 numbers that begin like a card",string.Join(" , ",Enumerable.Range(0,3000).Select(x => noCard()))+" , "+CARD,false),
				("the marks of the step itself","a\u0002b\u0006 "+CARD,false),
			};
		}

		///<summary>The number each company gave its transaction in GetCompanyNotes: made like a card's, as one in ten of such numbers is.</summary>
		public const string NumberOfVisa="4111111111111111";
		public const string NumberOfMastercard="5555555555554444";
		public const string NumberOfAmericanExpress="378282246310005";

		///<summary>What this program writes into a payment's note for each card company, with the transaction's own number in it, and that number.</summary>
		public static List<(string Company,string Note,string Number)> GetCompanyNotes() {
			List<(string Company,string Note,string Number)> listNotes=new List<(string Company,string Note,string Number)>();
			foreach(string number in new[] { NumberOfVisa,NumberOfMastercard,NumberOfAmericanExpress }) {
				listNotes.Add(("PayConnect","Transaction Type: SALE\r\nStatus: Approved\r\nAmount: $50.00\r\nCard Type: VISA\r\nAccount: XXXXXXXXXXXX1111\r\nAuth Code: 000064\r\nRef Number: "+number,number));
				listNotes.Add(("PayConnect, not answered","Response from PayConnect:\r\nStatus: Error 5\r\nDescription: none\r\nRef Number: "+number,number));
				listNotes.Add(("PaySimple",new PaySimple.ApiResponse { TransType=PaySimple.TransType.SALE,Status="Authorized",AuthCode="000064",Amount=50,RefNumber=number }.ToNoteString(),number));
				listNotes.Add(("X-Charge","RESULT=SUCCESS\r\nTYPE=Purchase\r\nAPPROVALCODE=000064\r\nXCTRANSACTIONID="+number+"\r\nACCOUNT=XXXXXXXXXXXX1111\r\nAPPROVEDAMOUNT=50.00",number));
				listNotes.Add(("Global Payments V1, the terminal",new EdgeExpress.RcmResponse { RESULT="0",RESULTMSG="Success",APPROVEDAMOUNT="50.00",APPROVALCODE="000064",ACCOUNT="************1111",
					TRANSACTIONID=number }.GetPayNote(),number));
				listNotes.Add(("Global Payments V1, the web page",new XWebResponse { TransactionID=number,Amount=50,MaskedAcctNum="************1111",ResponseDescription="Approval",
					DateTUpdate=new DateTime(2026,12,1,9,30,0) }.GetFormattedNote(true),number));
				listNotes.Add(("Global Payments V2","Global Payments V2\r\nTransaction Type: Sale\r\nStatus: Approved\r\nAmount: $50.00\r\nAuth Code: 000064\r\n"+GlobalPaymentsV2.NoteLabelTransaction+": "+number,number));
			}
			return listNotes;
		}

		///<summary>What a void reads back out of the note, whichever company's it is.</summary>
		public static string GetNumberToVoid(string note) {
			CardTransactionToVoid cardTransactionToVoid=CardTransactionToVoid.ParseNote(note);
			return cardTransactionToVoid.RefNum+cardTransactionToVoid.TransactionId+cardTransactionToVoid.PaySimplePaymentId+cardTransactionToVoid.GlobalPaymentsV2Id;
		}

		private static bool IsCheckDigitRight(string number) {
			return number.Reverse().Select((x,i) => (x-'0')*(i%2+1)).Sum(x => x>9 ? x-9 : x)%10==0;
		}
	}
}
