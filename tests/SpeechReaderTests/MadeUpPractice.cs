// The practice the tests of the spoken exam's codes work with (SCRIBE-2, SCRIBE-2b), made up: its AutoCodes, buttons and procedure code list, described in plain words of the
// tests' own. No code or description of any published list. tests/OpenPmsApiTests compiles this file too, for the pictures of Setup > Chart > Dictation, Words.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Charting;

namespace SpeechReaderTests {
	///<summary>A practice's setup, made up: AutoCodes, buttons and codes of its own.</summary>
	internal sealed class PracticeSetup {
		public readonly PracticeCodes Codes=new PracticeCodes();

		public PracticeSetup AddCode(long codeNum,TreatmentArea treatmentArea,bool isHidden=false) {
			Codes.ListProcedureCodes.Add(new ProcedureCode { CodeNum=codeNum,ProcCode="Z"+codeNum,TreatArea=treatmentArea });
			if(isHidden) {
				Codes.HashSetCodeNumsHidden.Add(codeNum);
			}
			return this;
		}

		public long AddAutoCode(string description,params (long CodeNum,AutoCondition[] Conds)[] arrayItems) {
			long autoCodeNum=Codes.ListAutoCodes.Count+1;
			Codes.ListAutoCodes.Add(new AutoCode { AutoCodeNum=autoCodeNum,Description=description });
			foreach((long codeNum,AutoCondition[] arrayConds) in arrayItems) {
				long autoCodeItemNum=Codes.ListAutoCodeItems.Count+1;
				Codes.ListAutoCodeItems.Add(new AutoCodeItem { AutoCodeItemNum=autoCodeItemNum,AutoCodeNum=autoCodeNum,CodeNum=codeNum });
				Codes.ListAutoCodeConds.AddRange(arrayConds.Select(x => new AutoCodeCond { AutoCodeItemNum=autoCodeItemNum,Cond=x }));
			}
			return autoCodeNum;
		}

		public void AddButton(string description,params ProcButtonItem[] arrayItems) {
			long procButtonNum=Codes.ListProcButtons.Count+1;
			Codes.ListProcButtons.Add(new ProcButton { ProcButtonNum=procButtonNum,Description=description });
			foreach(ProcButtonItem procButtonItem in arrayItems) {
				procButtonItem.ProcButtonNum=procButtonNum;
				Codes.ListProcButtonItems.Add(procButtonItem);
			}
		}

		public void AddQuick(string description,long codeNum=0,string surf="",bool isLabel=false) {
			Codes.ListProcButtonQuicks.Add(new ProcButtonQuick { Description=description,CodeValue=codeNum==0 ? "" : "Z"+codeNum,Surf=surf,IsLabel=isLabel,
				YPos=Codes.ListProcButtonQuicks.Count });
		}

		///<summary>What most tests need: fillings by AutoCode, a crown, a root canal, an implant, bridges, dentures.</summary>
		public static PracticeSetup CreateUsual() {
			PracticeSetup practiceSetup=new PracticeSetup();
			foreach(long codeNum in new long[] { 101,102,103,111,112,113 }) {
				practiceSetup.AddCode(codeNum,TreatmentArea.Surf);
			}
			foreach(long codeNum in new long[] { 201,301,302,303,401,501,502,503,504,601,901 }) {
				practiceSetup.AddCode(codeNum,TreatmentArea.Tooth);
			}
			practiceSetup.AddCode(701,TreatmentArea.Arch).AddCode(702,TreatmentArea.Arch).AddCode(801,TreatmentArea.Mouth).AddCode(802,TreatmentArea.Quad);
			practiceSetup.AddAutoCode("Amalgam",(101,new[] { AutoCondition.One_Surf }),(102,new[] { AutoCondition.Two_Surf }),(103,new[] { AutoCondition.Three_Surf }));
			practiceSetup.AddAutoCode("Composite",(111,new[] { AutoCondition.One_Surf,AutoCondition.Posterior }),(112,new[] { AutoCondition.Two_Surf,AutoCondition.Posterior }),
				(113,new[] { AutoCondition.One_Surf,AutoCondition.Anterior }));
			practiceSetup.AddAutoCode("Root Canal",(301,new[] { AutoCondition.Anterior }),(302,new[] { AutoCondition.Premolar }),(303,new[] { AutoCondition.Molar }));
			practiceSetup.AddAutoCode("PFM Bridge",(501,new[] { AutoCondition.Pontic }),(502,new[] { AutoCondition.Retainer }));
			practiceSetup.AddAutoCode("Zirconia Bridge",(503,new[] { AutoCondition.Pontic }),(504,new[] { AutoCondition.Retainer }));
			practiceSetup.AddAutoCode("Denture",(701,new[] { AutoCondition.Maxillary }),(702,new[] { AutoCondition.Mandibular }));
			practiceSetup.AddButton("Crown",new ProcButtonItem { CodeNum=201 });
			practiceSetup.AddQuick("Implant",401);
			return practiceSetup;
		}
	}

	///<summary>The code list of a made-up practice, described in its own words.</summary>
	internal static class MadeUpList {
		public static PracticeSetup Add(PracticeSetup practiceSetup,long codeNum,TreatmentArea treatmentArea,string descript,string abbr="",string layman="",bool isProsth=false,
			ToothPaintingType paintType=ToothPaintingType.None,bool isHidden=false)
		{
			practiceSetup.AddCode(codeNum,treatmentArea,isHidden);
			ProcedureCode procedureCode=practiceSetup.Codes.ListProcedureCodes.Last();
			procedureCode.Descript=descript;
			procedureCode.AbbrDesc=abbr;
			procedureCode.LaymanTerm=layman;
			procedureCode.IsProsth=isProsth;
			procedureCode.PaintType=paintType;
			return practiceSetup;
		}

		public static PracticeSetup Create() {
			PracticeSetup practiceSetup=new PracticeSetup();
			string[] arrayCounts={ "one surface","two surfaces","three surfaces","four or more surfaces" };
			for(int i=0;i<4;i++) {
				Add(practiceSetup,1101+i,TreatmentArea.Surf,"Silver filling, "+arrayCounts[i],"Amalg"+(i+1),paintType:ToothPaintingType.FillingDark);
				Add(practiceSetup,1201+i,TreatmentArea.Surf,"White filling front tooth, "+arrayCounts[i],"Comp"+(i+1)+"SurfAnt",paintType:ToothPaintingType.FillingLight);
				Add(practiceSetup,1301+i,TreatmentArea.Surf,"White filling back tooth, "+arrayCounts[i]+", permanent","Comp"+(i+1)+"SurfPost",paintType:ToothPaintingType.FillingLight);
			}
			Add(practiceSetup,1401,TreatmentArea.Tooth,"Sealant per tooth","Seal");
			Add(practiceSetup,1402,TreatmentArea.Tooth,"Sealant repair per tooth");
			Add(practiceSetup,2101,TreatmentArea.Tooth,"Crown, porcelain fused to gold","PFMCrn",isProsth:true,paintType:ToothPaintingType.CrownDark);
			Add(practiceSetup,2102,TreatmentArea.Tooth,"Crown, all ceramic","CerCrn",isProsth:true,paintType:ToothPaintingType.CrownLight);
			Add(practiceSetup,2103,TreatmentArea.Tooth,"Crown, full gold",isProsth:true,paintType:ToothPaintingType.CrownDark);
			Add(practiceSetup,2104,TreatmentArea.Tooth,"Temporary crown");
			Add(practiceSetup,2105,TreatmentArea.Tooth,"Stainless crown, baby tooth");
			Add(practiceSetup,2106,TreatmentArea.Tooth,"3/4 ceramic crown");
			Add(practiceSetup,2107,TreatmentArea.Tooth,"Recement crown");
			Add(practiceSetup,2201,TreatmentArea.Tooth,"Buildup under a crown","BU");
			Add(practiceSetup,2202,TreatmentArea.Tooth,"Post and core","PostCore");
			Add(practiceSetup,3101,TreatmentArea.Tooth,"Root canal, anterior",paintType:ToothPaintingType.RCT);
			Add(practiceSetup,3102,TreatmentArea.Tooth,"Root canal, bicuspid",paintType:ToothPaintingType.RCT);
			Add(practiceSetup,3103,TreatmentArea.Tooth,"Root canal, molar",paintType:ToothPaintingType.RCT);
			Add(practiceSetup,3104,TreatmentArea.Tooth,"Root canal retreatment, molar");
			Add(practiceSetup,4101,TreatmentArea.Tooth,"Implant placement",paintType:ToothPaintingType.Implant);
			Add(practiceSetup,4102,TreatmentArea.Tooth,"Implant crown, ceramic",isProsth:true);
			Add(practiceSetup,4103,TreatmentArea.Tooth,"Implant crown, porcelain fused to gold",isProsth:true);
			Add(practiceSetup,5101,TreatmentArea.Tooth,"Pontic, porcelain fused to gold",isProsth:true,paintType:ToothPaintingType.BridgeDark);
			Add(practiceSetup,5102,TreatmentArea.Tooth,"Pontic, zirconia",isProsth:true,paintType:ToothPaintingType.BridgeLight);
			Add(practiceSetup,5201,TreatmentArea.Tooth,"Bridge retainer crown, porcelain fused to gold",isProsth:true);
			Add(practiceSetup,5202,TreatmentArea.Tooth,"Bridge retainer crown, zirconia",isProsth:true);
			Add(practiceSetup,6101,TreatmentArea.Arch,"Full upper denture",isProsth:true);
			Add(practiceSetup,6102,TreatmentArea.Arch,"Full lower denture",isProsth:true);
			Add(practiceSetup,6103,TreatmentArea.Arch,"Reline of a full upper denture");
			Add(practiceSetup,6201,TreatmentArea.ToothRange,"Upper partial denture",isProsth:true);
			Add(practiceSetup,7101,TreatmentArea.Mouth,"Night guard");
			Add(practiceSetup,7201,TreatmentArea.Quad,"Scaling and root planing, 4 or more teeth");
			Add(practiceSetup,7202,TreatmentArea.Quad,"Scaling and root planing, 1 to 3 teeth");
			return practiceSetup;
		}
	}
}
