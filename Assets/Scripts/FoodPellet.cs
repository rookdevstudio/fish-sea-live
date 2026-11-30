using UnityEngine;

namespace FishSeaLive
{
    public class FoodPellet : MonoBehaviour
    {
        private FishAgent fish;
        private FishSeaGame game;
        private Vector3 start;
        private float elapsed, duration;

        public void Setup(FishSeaGame owner, FishAgent target)
        {
            game = owner;
            fish = target;
            duration = Random.Range(.5f,.87f);
            start = game.KeepInWater(target.transform.position +
                new Vector3(Random.Range(-.45f,.45f),Random.Range(.8f,1.6f),-.4f),.26f);
            transform.position = start;
            transform.localScale = Vector3.one*.14f;
        }

        private void Update()
        {
            if (fish == null || fish.IsEliminated) { Destroy(gameObject); return; }
            elapsed += Time.deltaTime;
            Vector3 end = fish.MouthPosition;
            float t = Mathf.SmoothStep(0,1,elapsed/duration);
            transform.position = Vector3.Lerp(start,end,t)+Vector3.right*Mathf.Sin(elapsed*9)*.07f*(1-t);
            transform.localScale = Vector3.one*Mathf.Lerp(.14f,.055f,t*t*t);
            if (elapsed < duration) return;
            game.FeedFeedback(end);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (game != null) game.ReleasePellet(this);
        }
    }
}
