// ELIG-HSD (docs/specs/eligibility-frequency-import.md): the frequency an eligibility response (271) states for a procedure in its HSD
// segment, read as one of the program's four frequency forms or not imported. The reader without a database, then whole limitation lines through
// the EB271 constructor against the scratch database (made-up Z codes). Synthetic segments only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace M2HISTTests {
	[TestClass]
	public class EligibilityFrequencyTests {
		private const string CODE_PROPHY="Z1110";
		private const string CODE_CROWN="Z2740";
		private const string CODE_FMX="Z0210";

		private static X12Segment Seg(string text) {
			return new X12Segment(text,new X12Separators());
		}

		private static HsdFrequency Read(string hsd,out string reason) {
			return X12HsdFrequency.Read(Seg(hsd),out reason);
		}

		private static void AssertForm(string hsd,BenefitQuantity quantityQualifier,BenefitTimePeriod timePeriod,int quantity) {
			string reason;
			HsdFrequency frequency=Read(hsd,out reason);
			Assert.IsNotNull(frequency,hsd+": "+reason);
			Assert.AreEqual(quantityQualifier,frequency.QuantityQualifier,hsd);
			Assert.AreEqual(timePeriod,frequency.TimePeriod,hsd);
			Assert.AreEqual(quantity,(int)frequency.Quantity,hsd);
		}

		private static void AssertRefused(string hsd,string fragment) {
			string reason;
			Assert.IsNull(Read(hsd,out reason),hsd);
			StringAssert.Contains(reason,fragment,hsd);
		}

		#region The reader
		[TestMethod]
		public void Read_TheFourForms_AsAPersonEntersThem() {
			AssertForm("HSD*VS*1***21*5",BenefitQuantity.Years,BenefitTimePeriod.None,5);//Every 5 Years
			AssertForm("HSD*VS*1***21",BenefitQuantity.Years,BenefitTimePeriod.None,1);//no HSD06: every 1 year
			AssertForm("HSD*VS*1***21*1",BenefitQuantity.Years,BenefitTimePeriod.None,1);
			AssertForm("HSD*VS*2***23*1",BenefitQuantity.NumberOfServices,BenefitTimePeriod.CalendarYear,2);//2 Per Benefit Year
			AssertForm("HSD*VS*2***22",BenefitQuantity.NumberOfServices,BenefitTimePeriod.ServiceYear,2);
			AssertForm("HSD*VS*1***34*6",BenefitQuantity.Months,BenefitTimePeriod.None,6);//Every 6 Months
			AssertForm("HSD*VS*2***34*12",BenefitQuantity.NumberOfServices,BenefitTimePeriod.NumberInLast12Months,2);//2 in Last 12 Months
			AssertForm("HSD*FL*1***21*3",BenefitQuantity.Years,BenefitTimePeriod.None,3);//units count services too
			AssertForm("HSD**1***21*3",BenefitQuantity.Years,BenefitTimePeriod.None,3);
			AssertForm("HSD*VS*2.0***23*1.0",BenefitQuantity.NumberOfServices,BenefitTimePeriod.CalendarYear,2);//X12 decimals
			AssertForm("HSD*VS*1***21*5~",BenefitQuantity.Years,BenefitTimePeriod.None,5);//a terminator left on the last element
		}

		[TestMethod]
		public void Read_WhatTheProgramCannotStore_Refused() {
			AssertRefused("HSD*VS*2***21*3","2 in 3 year(s)");//2 every 3 years
			AssertRefused("HSD*VS*2***21*1","2 in 1 year(s)");//a year that is neither a service nor a calendar year
			AssertRefused("HSD*VS*2***23*2","2 in 2 benefit years");
			AssertRefused("HSD*VS*2***34*6","2 in 6 months");
			AssertRefused("HSD*VS*1***32","'32' is not years");//lifetime
			AssertRefused("HSD*VS*1***7*30","'7' is not years");//days: in the list of time periods, with none to store
			AssertRefused("HSD*VS*1***99*1","'99' is not years");//not in the list at all (24.3 dereferenced null)
			AssertRefused("HSD*VS*1","HSD05");
			AssertRefused("HSD*DY*999***7","HSD01 DY");
			AssertRefused("HSD*VS****21*5","HSD02 ''");
			AssertRefused("HSD*VS*0***21*5","HSD02 '0'");
			AssertRefused("HSD*VS*256***23*1","HSD02 '256'");
			AssertRefused("HSD*VS*1.5***23*1","HSD02 '1.5'");
			AssertRefused("HSD*VS*1***21*300","HSD06 '300'");
			AssertRefused("HSD*VS*1***21*x","HSD06 'x'");
			AssertRefused("HSD*VS*12*WK*3*34*1","HSD03 'WK'");//12 visits in a month, 3 a week: came as 12 in 1 month
			AssertRefused("HSD*VS*1**2*21*5","HSD04 '2'");
			AssertRefused("HSD*VS*2***23*1*1","HSD07 '1'");
			AssertRefused("HSD*VS*2***23*1**A","HSD08 'A'");
			string reason;
			Assert.IsNull(X12HsdFrequency.Read(null,out reason));
			Assert.IsNull(X12HsdFrequency.Read(Seg("MSG*X"),out reason));
		}
		#endregion The reader

		#region Whole lines
		private static void BeginDb() {
			M2HistDb.Begin();
			foreach(string procCode in new[] { CODE_PROPHY,CODE_CROWN,CODE_FMX }) {
				ProcedureCodeT.CreateProcCode(procCode);
			}
			ProcedureCodes.RefreshCache();
		}

		///<summary>The limitation line with EB13 procCode, as the API sends it (no EB09 or EB10), or with EB09 VS and EB10 the HSD's quantity.</summary>
		private static EB271 Line(string serviceType,string procCode,string hsd,bool hasEb09) {
			string quantity=hsd.Split('*')[2];
			//EB01 F, EB03 service type, EB04 to EB08 empty, EB09 and EB10, EB11 and EB12 empty, EB13 AD:code.
			string eb="EB*F**"+serviceType+"*****"+(hasEb09 ? "*VS*"+quantity : "**")+"***AD:"+procCode;
			X12Segment segEb=Seg(eb);
			Assert.AreEqual("AD:"+procCode,segEb.Get(13),"EB13 is element 13: "+eb);
			Assert.AreEqual(hasEb09 ? "VS" : "",segEb.Get(9),"EB09: "+eb);
			return new EB271(segEb,false,false,Seg(hsd));
		}

		[DataTestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void Constructor_TheRequestsVectors(bool hasEb09) {
			BeginDb();
			Benefit benefit=Line("41",CODE_PROPHY,"HSD*VS*2***23*1",hasEb09).Benefitt;
			Assert.IsNotNull(benefit,"2 per calendar year");
			Assert.AreEqual(FrequencyOptions._PerBenefitYear,benefit.GetFrequencyOption());
			Assert.AreEqual(BenefitTimePeriod.CalendarYear,benefit.TimePeriod);
			Assert.AreEqual(2,(int)benefit.Quantity);
			Assert.AreEqual(ProcedureCodes.GetCodeNum(CODE_PROPHY),benefit.CodeNum);
			Assert.AreEqual(InsBenefitType.Limitations,benefit.BenefitType);
			benefit=Line("36",CODE_CROWN,"HSD*VS*1***21*5",hasEb09).Benefitt;
			Assert.IsNotNull(benefit,"every 5 years");
			Assert.AreEqual(FrequencyOptions.Every_Years,benefit.GetFrequencyOption());
			Assert.AreEqual(5,(int)benefit.Quantity);
			Assert.AreEqual(BenefitTimePeriod.None,benefit.TimePeriod);
			benefit=Line("23",CODE_FMX,"HSD*VS*1***21*3",hasEb09).Benefitt;
			Assert.AreEqual(FrequencyOptions.Every_Years,benefit.GetFrequencyOption());
			Assert.AreEqual(3,(int)benefit.Quantity);
			benefit=Line("41",CODE_PROPHY,"HSD*VS*2***22*1",hasEb09).Benefitt;
			Assert.AreEqual(FrequencyOptions._PerBenefitYear,benefit.GetFrequencyOption());
			Assert.AreEqual(BenefitTimePeriod.ServiceYear,benefit.TimePeriod);
			Assert.AreEqual(2,(int)benefit.Quantity);
			EB271 eb271Refused=Line("36",CODE_CROWN,"HSD*VS*2***21*3",hasEb09);
			Assert.IsNull(eb271Refused.Benefitt,"2 every 3 years: not imported.");
			StringAssert.Contains(eb271Refused.HsdRefusal,"2 in 3 year(s)");
			Assert.AreNotEqual("",eb271Refused.GetDescription(false,false),"The line is still shown with its description.");
		}

		///<summary>Each whole percent of an answer arrives as itself, whether the payer says what it pays or what the patient pays. 0.29, 0.57 and 0.58 came as 28, 56 and 57, and turned around one too high.</summary>
		[TestMethod]
		public void Constructor_Percentages_ArriveWhole() {
			BeginDb();
			for(int percent=0;percent<=100;percent++) {
				string text=(percent/100m).ToString(System.Globalization.CultureInfo.InvariantCulture);
				X12Segment segEb=Seg("EB*A*IND*41*****"+text);
				Assert.AreEqual(text,segEb.Get(8),"EB08 is element 8.");
				Assert.AreEqual(percent,new EB271(segEb,false,true).Benefitt.Percent,"The insurance pays "+text);
				Assert.AreEqual(100-percent,new EB271(segEb,false,false).Benefitt.Percent,"The patient pays "+text);
			}
			Assert.AreEqual(67,new EB271(Seg("EB*A*IND*41*****.333"),false,false).Benefitt.Percent,"A third.");
		}

		///<summary>A frequency with the level Individual, as many payers send it, was stored with it. The estimates and the frequencies of Edit Benefits know a frequency without a level only, so it had no effect.</summary>
		[TestMethod]
		public void AFrequencyForEachPerson_IsStoredAsAPersonEntersIt() {
			BeginDb();
			foreach(string level in new[] { "","IND" }) {
				Benefit benefit=new EB271(Seg("EB*F*"+level+"*41**********AD:"+CODE_PROPHY),false,false,Seg("HSD*VS*2***23*1")).Benefitt;
				Assert.AreEqual(BenefitCoverageLevel.None,benefit.CoverageLevel,level);
				Assert.IsTrue(Benefits.IsFrequencyLimitation(benefit,isQuantityRequired:true),level);
			}
			EB271 eb271=new EB271(Seg("EB*F*FAM*41**********AD:"+CODE_PROPHY),false,false,Seg("HSD*VS*2***23*1"));
			Assert.IsNull(eb271.Benefitt,"Twice for the whole family is not twice for each person.");
			StringAssert.Contains(eb271.GetNotReadText(),"for the whole family");
			Assert.AreEqual(BenefitCoverageLevel.Individual,new EB271(Seg("EB*F*IND*30***23*1500"),false,false).Benefitt.CoverageLevel,"An amount keeps its level.");
		}

		[TestMethod]
		public void Constructor_UnknownPeriod_NotImported_NoException() {
			BeginDb();
			EB271 eb271=Line("41",CODE_PROPHY,"HSD*VS*1***99*1",false);
			Assert.IsNull(eb271.Benefitt);
			StringAssert.Contains(eb271.HsdRefusal,"'99'");
		}

		///<summary>What is not taken over is said, with the payer's own segment. A limit without a procedure was imported without its frequency.</summary>
		[TestMethod]
		public void WhatIsNotRead_IsSaid() {
			BeginDb();
			Assert.AreEqual("Not read: HSD*VS*2***21*3. 2 in 3 year(s) is not a frequency the program can store.",Line("36",CODE_CROWN,"HSD*VS*2***21*3",false).GetNotReadText());
			StringAssert.StartsWith(Line("36",CODE_CROWN,"HSD*VS*999***7",false).GetNotReadText(),"Not read: HSD*VS*999***7. HSD02 '999'");
			Assert.AreEqual("",Line("41",CODE_PROPHY,"HSD*VS*2***23*1",false).GetNotReadText());
			EB271 eb271=new EB271(Seg("EB*F**41"),false,false,Seg("HSD*VS*2***23*1"));
			Assert.IsNull(eb271.Benefitt,"It was a limit of nothing.");
			StringAssert.Contains(eb271.GetNotReadText(),"names no procedure");
			eb271=new EB271(Seg("EB*F**41**23**500"),false,false,Seg("HSD*VS*2***23*1"));
			Assert.IsNull(eb271.Benefitt,"$500 a year, and only twice: not without the second part.");
			Assert.AreEqual(500,new EB271(Seg("EB*F**41**23**500"),false,false).Benefitt.MonetaryAmt);
		}

		[TestMethod]
		public void X271_PairsTheHsdWithItsLine() {
			BeginDb();
			string text="ISA*00*          *00*          *ZZ*SENDER         *ZZ*RECEIVER       *251201*1200*^*00501*000000001*0*P*:~"
				+"GS*HB*SENDER*RECEIVER*20251201*1200*1*X*005010X279A1~ST*271*0001*005010X279A1~BHT*0022*11*1*20251201*1200~"
				+"HL*1**20*1~NM1*PR*2*EXAMPLE PAYER*****PI*00000~HL*2*1*21*1~NM1*1P*2*EXAMPLE DENTAL*****XX*1234567893~"
				+"HL*3*2*22*0~NM1*IL*1*DOE*JANE****MI*X0000001~"
				+"EB*F**36**********AD:"+CODE_CROWN+"~HSD*VS*1***21*5~"
				+"EB*F**41**********AD:"+CODE_PROPHY+"~HSD*VS*2***23*1~"
				+"EB*F**23**********AD:"+CODE_FMX+"~HSD*VS*2***23*1~HSD*VS*1***34*6~"
				+"SE*12*0001~GE*1*1~IEA*1*000000001~";
			X271 x271=new X271(text);
			List<EB271> listEb271s=x271.GetListEB(false,false);
			Benefit benefitCrown=listEb271s.Find(x => x.Benefitt!=null && x.Benefitt.CodeNum==ProcedureCodes.GetCodeNum(CODE_CROWN))?.Benefitt;
			Assert.IsNotNull(benefitCrown);
			Assert.AreEqual(FrequencyOptions.Every_Years,benefitCrown.GetFrequencyOption());
			Assert.AreEqual(5,(int)benefitCrown.Quantity);
			Benefit benefitProphy=listEb271s.Find(x => x.Benefitt!=null && x.Benefitt.CodeNum==ProcedureCodes.GetCodeNum(CODE_PROPHY))?.Benefitt;
			Assert.IsNotNull(benefitProphy);
			Assert.AreEqual(2,(int)benefitProphy.Quantity);
			Assert.AreEqual(BenefitTimePeriod.CalendarYear,benefitProphy.TimePeriod);
			EB271 eb271Two=listEb271s.Find(x => x.Segment.Get(13,2)==CODE_FMX);
			Assert.IsNull(eb271Two.Benefitt,"Two frequencies: the second was left out without a word.");
			StringAssert.Contains(eb271Two.GetNotReadText(),"a second frequency");
		}
		#endregion Whole lines
	}
}
