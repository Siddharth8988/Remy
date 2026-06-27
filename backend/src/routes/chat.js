const express = require('express');
const router = express.Router();
const otterAgentService = require('../services/otterAgentService');
const dbService = require('../services/dbService');
const aggregatorService = require('../services/aggregatorService');

// POST /api/chat - Conversational messaging interface with deadline context
router.post('/', async (req, res) => {
  const { message, userId } = req.body;
  if (!message) {
    return res.status(400).json({ error: 'Message payload body is required' });
  }

  try {
    let tasksContext = [];

    // Optional: If userId is supplied, dynamically pull background tracking data to contextualize the AI
    if (userId) {
      try {
        const tokens = await dbService.getUserTokens(userId);
        if (tokens) {
          const rawPipeline = await aggregatorService.processAllSources(tokens);
          if (rawPipeline && rawPipeline.data) {
            // Flatten context data for the prompt engine injection
            tasksContext = [
              ...(rawPipeline.data.calendar || []),
              ...(rawPipeline.data.classroom || [])
            ];
          }
        }
      } catch (contextError) {
        console.warn('[REMY Chat Context Warning] Continuing conversation without source sync:', contextError.message);
      }
    }

    // Pass discussion prompt and context into the agent layer
    const agentReply = await otterAgentService.generateResponse(message, tasksContext);

    res.status(200).json({
      success: true,
      reply: agentReply
    });
  } catch (error) {
    console.error('[REMY Chat Route Error]:', error.message);
    res.status(500).json({ error: 'Chat routing interface encountered an unexpected core fault' });
  }
});

module.exports = router;
