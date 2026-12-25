using System;
using System.Diagnostics;
using System.IO;
using CodeBase;

namespace OpenPmsDentalBusiness.Eclaims
{
	///<summary>ClaimX. added by RSM 7/27/11</summary>
	public class ClaimX{
		public ClaimX()
		{
			
		}

		///<summary>Starts the client program, which takes the batch's file. The claims count as sent also when it does not start (Reason): their file is there for
		///it.</summary>
		public static ClaimLaunchResult Launch(Clearinghouse clearinghouseClin,int batchNum) {//called from Eclaims.cs. Clinic-level clearinghouse passed in.
			try{
				//call the client program
				ODFileUtils.ProcessStart(clearinghouseClin.ClientProgram);
			}
			catch(Exception ex){
				//X12.Rollback(clearhouse,batchNum);//doesn't actually do anything
				return ClaimLaunchResult.Sent(ClaimHandedOver.FileWritten,ex.Message);
			}
			return ClaimLaunchResult.Sent(ClaimHandedOver.ProgramStarted);
		}


	}
}
