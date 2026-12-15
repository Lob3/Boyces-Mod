public static class BondTests
{
    private static void Check(bool ok,string label)
    {
        if (!ok) throw new System.Exception(label);
    }
    public static void Run()
    {
        foreach (double start in new double[] { 0, 1.25, 190000.875 })
        {
            var delayed = new BondClock();
            Check(delayed.Start(start+1.25,1.25f) && !delayed.Visible(start+2.34) &&
                delayed.Visible(start+2.36) && !delayed.Active(start+3.59) &&
                delayed.Active(start+3.61) && delayed.Ready(start+93.61),"Peer start offset");
            var bond = new BondClock();
            double on = start+BondClock.Length, off = on+60, ready = off+30;
            Check(bond.Ready(start) && !bond.Spend(start) && bond.Start(start),"Initial state");
            Check(!bond.Active(on-.001) && !bond.Spend(on-.001) && !bond.Start(on-.001),"Reveal");
            Check(!bond.Visible(start+2.34) && bond.Visible(start+2.36) && !bond.Spend(start+2.36),"Reveal before play");
            Check(bond.Active(on) && bond.Remaining==2 && bond.SecondsLeft(on)==60,"Start of form");
            Check(bond.Spend(on) && bond.Remaining==1 && !bond.Start(on),"First throw");
            Check(bond.Remaining==1 && bond.SecondsLeft(on+58)==2 && bond.Recovery(on+58)==0,"No recharge in form");
            Check(bond.Spend(off-.001) && !bond.Spend(off-.001) && bond.Remaining==0,"Last instant and third press");
            Check(!bond.Active(off) && !bond.Spend(off) && !bond.Ready(off) && bond.Recovery(off)==0,"Reversion");
            Check(bond.Recovery(off+18)==18 && !bond.Start(ready-.001),"No early reset");
            Check(bond.Start(ready) && bond.Remaining==2 && !bond.Active(ready),"Second transformation");
            Check(!bond.Spend(ready+BondClock.Length+60) && !bond.Active(ready+BondClock.Length+60),"Unused throws expire");
            Check(bond.Start(ready+BondClock.Length+90) && bond.Remaining==2,"Unused throws do not accumulate");
        }
        System.Console.WriteLine("Battle Bond timing, charges, expiry and consecutive cycles passed.");
    }
}
