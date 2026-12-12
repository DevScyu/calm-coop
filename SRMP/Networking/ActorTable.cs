using System.Collections.Generic;
using System.Linq;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// Actors by network ID. A scene load or a game-side destroy can kill an actor without announcing it,
    /// and reading a property of a destroyed Unity object throws, so a lookup drops any entry whose
    /// actor is gone and reports it as unknown.
    /// </summary>
    public class ActorTable : Dictionary<int, NetworkActor>
    {
        public new bool TryGetValue(int id, out NetworkActor actor)
        {
            if (base.TryGetValue(id, out actor) && actor != null)
            {
                return true;
            }
            if (base.ContainsKey(id))
            {
                SRMP.Log($"Dropped destroyed actor {id} from the table");
                Remove(id);
            }
            actor = null;
            return false;
        }

        public new bool ContainsKey(int id)
        {
            return TryGetValue(id, out _);
        }

        public void RemoveDestroyed()
        {
            foreach (var id in this.Where(entry => entry.Value == null).Select(entry => entry.Key).ToList())
            {
                Remove(id);
            }
        }
    }
}
