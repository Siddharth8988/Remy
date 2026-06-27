const express = require('express');
const router = express.Router();
const dbService = require('../services/dbService');
const aggregatorService = require('../services/aggregatorService');

// POST /api/tasks/sync - Trigger deep scraper pipeline for a user
router.post('/sync', async (req, res) => {
  const { userId } = req.body;
  if (!userId) {
    return res.status(400).json({ error: 'Parameter userId is mandatory' });
  }

  try {
    // 1. Fetch user authentication profiles from Firestore
    const tokens = await dbService.getUserTokens(userId);
    if (!tokens) {
      return res.status(404).json({ error: 'Active Google OAuth context not found for this profile' });
    }

    // 2. Pass credentials down into parallel extraction logic layers
    const pipelineResult = await aggregatorService.processAllSources(tokens);
    
    res.status(200).json({
      success: true,
      userId,
      timestamp: new Date().toISOString(),
      summary: pipelineResult
    });
  } catch (error) {
    console.error('[REMY Sync Route Error]:', error.message);
    res.status(500).json({ error: 'Internal data compilation engine breakdown' });
  }
});

module.exports = router;
