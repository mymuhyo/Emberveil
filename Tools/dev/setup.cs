var g=UnityEngine.Object.FindAnyObjectByType<Emberveil.Game>();
UnityEngine.Time.timeScale=1f; g.Autopilot=false; Emberveil.SaveData.Current.tutorialDone=true;
g.ChooseHero(HERO); g.Menus.StartMatch(); return 1;
