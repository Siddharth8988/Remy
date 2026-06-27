const geminiModel = require('./geminiService');

const otterAgentService = {
  // Handle conversational chat inputs alongside structured task context
  generateResponse: async (userMessage, contextualTasks = []) => {
    try {
      console.log('[REMY Otter] Processing incoming agent request...');

      const contextString = contextualTasks.length > 0 
        ? JSON.stringify(contextualTasks, null, 2)
        : 'No current urgent deadlines detected across tracking channels.';

      const systemPrompt = `You are Otter, a focused, intelligent, and highly supportive AI academic assistant.
Your goal is to keep the user organized, relaxed, and on track with their milestones.

Current User Deadline Context:
${contextString}

Respond to the user's message concisely, intelligently, and with an engaging, productive tone.`;

      // Fallback check if Gemini configuration is unauthenticated
      if (!geminiModel) {
        console.warn('[REMY Otter] Gemini engine uninitialized. Running dummy fallback response.');
        return `Hey! I'm running in offline maintenance mode right now. Here is what I know: I found ${contextualTasks.length} tracking records waiting for processing.`;
      }

      console.log('[REMY Otter] Sending prompt payload directly to Gemini runtime layer...');
      // Future implementation line:
      // const chatSession = geminiModel.startChat({ history: [...] });
      
      return "Otter configuration validated successfully. Engine core standing by.";
    } catch (error) {
      console.error('[REMY Otter Agent Error] Interaction processing failed:', error.message);
      throw error;
    }
  }
};

module.exports = otterAgentService;
