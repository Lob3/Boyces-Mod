#Requires -Version 7.0
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2')
$ErrorActionPreference = 'Stop'
$core = Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$null = [Reflection.Assembly]::LoadFrom($core)
$refs = @($core) + @(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll' | ForEach-Object FullName)
$source = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/Swift.cs')
$methods = $source.Substring($source.IndexOf('        private sealed class Star'))
$methods = $methods.Substring(0,$methods.IndexOf('        private void Point'))
$methods = $methods -replace '(?s)private Mesh mesh;.*?private bool Enemy','private bool Enemy'
$test = @"
using UnityEngine;
using System.Collections.Generic;
public class SwiftTest
{
    class Obj { public static implicit operator bool(Obj o)=>o!=null; }
    enum TeamIndex { Neutral, Player, Monster }
    class Team : Obj { public TeamIndex teamIndex=TeamIndex.Monster; }
    class TeamMask {
        public static TeamMask GetEnemyTeams(TeamIndex team)=>new TeamMask();
        public bool HasTeam(TeamIndex index)=>index==TeamIndex.Monster;
    }
    public struct DamageTypeCombo {}
    class DamageInfo {
        public object attacker, inflictor;
        public float damage,procCoefficient;
        public Vector3 position;
        public bool crit,rejected=false;
        public DamageTypeCombo damageType;
    }
    class Health : Obj {
        public bool alive=true;
        public float total;
        public void TakeDamage(DamageInfo hit)=>total+=hit.damage;
    }
    class CharacterBody : Obj {
        public static List<CharacterBody> readOnlyInstancesList=new List<CharacterBody>();
        public Team teamComponent=new Team();
        public Health healthComponent=new Health();
        public bool isPlayerControlled=false;
        public float radius=.5f;
        public Vector3 corePosition;
        public object gameObject=>this;
    }
    class GlobalEventManager:Obj {
        public static GlobalEventManager instance=new GlobalEventManager();
        public void OnHitEnemy(DamageInfo hit,object target){}
        public void OnHitAll(DamageInfo hit,object target){}
    }
    object gameObject=>this;
    static class NetworkServer { public static bool active; }
    static class Time { public static float fixedDeltaTime; }
$methods
    public static void Verify()
    {
        int count=0;
        foreach(int hz in new[]{30,50,60,120})
        foreach(bool server in new[]{false,true})
        foreach(float distance in new[]{3f,15f,48f,92f})
        {
            var test=new SwiftTest();
            Time.fixedDeltaTime=1f/hz;
            NetworkServer.active=server;
            test.body=new CharacterBody();
            test.body.teamComponent.teamIndex=TeamIndex.Player;
            var list=CharacterBody.readOnlyInstancesList;
            list.Clear();
            var target=new CharacterBody{corePosition=new Vector3(1,0,distance)};
            var backup=new CharacterBody{corePosition=new Vector3(3,0,distance)};
            list.Add(test.body); list.Add(new CharacterBody{isPlayerControlled=true});
            list.Add(new CharacterBody{teamComponent=new Team{teamIndex=TeamIndex.Neutral}});
            list.Add(target); list.Add(backup);
            for(int j=0;j<7;j++)test.Fire(Vector3.zero,Vector3.forward,4.5f,false,new DamageTypeCombo());
            if(test.shots[0].target!=target)throw new System.Exception("Target priority");
            target.healthComponent.alive=false;
            for(int i=0;i<2*hz+2;i++){
                backup.corePosition+=Vector3.right*Time.fixedDeltaTime*6;
                test.FixedUpdate();
            }
            if(test.shots.Count!=0 || target.healthComponent.total!=0 || backup.healthComponent.total!=(server?31.5f:0))
                throw new System.Exception("Impact mismatch at "+hz+" Hz "+distance+"m "+backup.healthComponent.total);
            count++;
        }
        System.Console.WriteLine("PASS "+count+" Swift volleys with moving targets, retargeting and server-only damage");
    }
}
"@
Add-Type -TypeDefinition $test -ReferencedAssemblies $refs
[SwiftTest]::Verify()
