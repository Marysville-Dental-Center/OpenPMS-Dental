using System;
using System.Diagnostics;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalBusiness.Eclaims
{
	/// <summary>
	/// Summary description for AOS. added by SPK 7/13/05
	/// </summary>
	public class AOS{
		public AOS()
		{
			
		}

		///<summary>Starts the client program, which takes the batch's file. The claims count as sent also when it does not start (Reason): their file is there for
		///it.</summary>
		public static ClaimLaunchResult Launch(Clearinghouse clearinghouseClin,int batchNum){ //called from Eclaims.cs. Clinic-level clearinghouse passed in.
			try{
				//call the client program
				ODFileUtils.ProcessStart(clearinghouseClin.ClientProgram);
			}
			catch(Exception ex){
				//X12.Rollback(clearinghouseClin,batchNum);//doesn't actually do anything
				return ClaimLaunchResult.Sent(ClaimHandedOver.FileWritten,ex.Message);
			}
			return ClaimLaunchResult.Sent(ClaimHandedOver.ProgramStarted);
		}


	}
}
