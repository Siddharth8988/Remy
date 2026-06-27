const db = require('../config/firestore');

const dbService = {
  // Save or update user sync tokens
  saveUserTokens: async (userId, tokens) => {
    try {
      const userRef = db.collection('users').doc(userId);
      const data = {
        tokens,
        updatedAt: new Date().toISOString()
      };
      // Merge ensures we don't accidentally wipe profile data if added later
      await userRef.set(data, { merge: true });
      console.log(`[REMY DB] Tokens successfully updated for user: ${userId}`);
      return true;
    } catch (error) {
      console.error(`[REMY DB Error] saveUserTokens failed for ${userId}:`, error.message);
      throw error;
    }
  },

  // Retrieve tokens for a specific user profile
  getUserTokens: async (userId) => {
    try {
      const userDoc = await db.collection('users').doc(userId).get();
      if (!userDoc.exists) {
        return null;
      }
      return userDoc.data().tokens;
    } catch (error) {
      console.error(`[REMY DB Error] getUserTokens failed for ${userId}:`, error.message);
      throw error;
    }
  }
};

module.exports = dbService;
