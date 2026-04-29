using Microsoft.Bot.Builder;
using Microsoft.Bot.Schema;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace EchoBot2.Bots
{
    public class EchoBot : ActivityHandler
    {
        // Хранилище постов пользователей
        private static Dictionary<string, List<UserPost>> userPosts = new();

        // Временное хранилище для диалога (FSM)
        private static Dictionary<string, PostCreationState> userStates = new();

        protected override async Task OnMessageActivityAsync(ITurnContext<IMessageActivity> turnContext, CancellationToken cancellationToken)
        {
            var userMessage = turnContext.Activity.Text;
            var userId = turnContext.Activity.From.Id;

            // Обработка команд
            if (userMessage == "/start")
            {
                await SendWelcomeMessage(turnContext, cancellationToken);
            }
            else if (userMessage == "/help")
            {
                await SendHelpMessage(turnContext, cancellationToken);
            }
            else if (userMessage == "/create")
            {
                await StartPostCreation(turnContext, cancellationToken);
            }
            else if (userMessage == "/myposts")
            {
                await ShowMyPosts(turnContext, cancellationToken);
            }
            else
            {
                // Проверяем, находится ли пользователь в процессе создания поста
                if (userStates.ContainsKey(userId))
                {
                    var state = userStates[userId];

                    if (state.Step == PostStep.WaitingForTopic)
                    {
                        // Сохраняем тему и предлагаем выбрать тональность
                        state.Topic = userMessage;
                        state.Step = PostStep.WaitingForTonality;

                        var replyText = @"✏️ Тема сохранена!

🎨 *Выберите тональность поста:*

1️⃣ Экспертная (деловой, авторитетный тон)
2️⃣ Дружеская (теплый, душевный тон)  
3️⃣ Дерзкая (провокационный, яркий тон)

Напишите номер 1, 2 или 3";

                        await turnContext.SendActivityAsync(MessageFactory.Text(replyText, replyText), cancellationToken);
                    }
                    else if (state.Step == PostStep.WaitingForTonality)
                    {
                        // Генерируем пост на основе выбранной тональности
                        string tonalityName;
                        string postContent;

                        switch (userMessage)
                        {
                            case "1":
                                tonalityName = "Экспертная";
                                postContent = GenerateExpertPost(state.Topic);
                                break;
                            case "2":
                                tonalityName = "Дружеская";
                                postContent = GenerateFriendlyPost(state.Topic);
                                break;
                            case "3":
                                tonalityName = "Дерзкая";
                                postContent = GenerateBoldPost(state.Topic);
                                break;
                            default:
                                await turnContext.SendActivityAsync(MessageFactory.Text("Пожалуйста, выберите 1, 2 или 3"), cancellationToken);
                                return;
                        }

                        // Сохраняем пост
                        if (!userPosts.ContainsKey(userId))
                        {
                            userPosts[userId] = new List<UserPost>();
                        }

                        var newPost = new UserPost
                        {
                            Id = userPosts[userId].Count + 1,
                            Topic = state.Topic,
                            Tonality = tonalityName,
                            Content = postContent,
                            CreatedAt = DateTime.Now
                        };
                        userPosts[userId].Add(newPost);

                        // Очищаем состояние диалога
                        userStates.Remove(userId);

                        // Отправляем готовый пост
                        var result = $@"✅ *Ваш пост готов!*

📌 Тема: {state.Topic}
🎨 Тональность: {tonalityName}

{postContent}

---
Чтобы создать новый пост, введите /create
Чтобы посмотреть мои посты, введите /myposts";

                        await turnContext.SendActivityAsync(MessageFactory.Text(result, result), cancellationToken);
                    }
                }
                else
                {
                    await turnContext.SendActivityAsync(MessageFactory.Text($"❓ Неизвестная команда. Введите /help для списка команд."), cancellationToken);
                }
            }
        }

        private async Task SendWelcomeMessage(ITurnContext<IMessageActivity> turnContext, CancellationToken cancellationToken)
        {
            var welcomeText = @"🤖 *Добро пожаловать в PR-помощник!*

Я помогу вам создавать качественные посты для социальных сетей.

*📋 Доступные команды:*
/create - создать новый пост
/myposts - посмотреть мои посты
/help - помощь

*🔗 Полезные ресурсы:*
• LiveDune - аналитика Instagram: https://livedune.ru
• Popsters - анализ вовлеченности: https://popsters.ru  
• Canva - дизайн для соцсетей: https://canva.com

Начните с команды /create!";

            await turnContext.SendActivityAsync(MessageFactory.Text(welcomeText, welcomeText), cancellationToken);
        }

        private async Task SendHelpMessage(ITurnContext<IMessageActivity> turnContext, CancellationToken cancellationToken)
        {
            var helpText = @"📚 *Справка по использованию*

*/create* - начать создание нового поста
  ˪ Введите тему
  ˪ Выберите тональность (1-3)
  ˪ Получите готовый пост

*/myposts* - показать все сохраненные посты

*/help* - показать эту справку

*/start* - начать заново

💡 *Совет:* Посты автоматически сохраняются в истории!";

            await turnContext.SendActivityAsync(MessageFactory.Text(helpText, helpText), cancellationToken);
        }

        private async Task StartPostCreation(ITurnContext<IMessageActivity> turnContext, CancellationToken cancellationToken)
        {
            var userId = turnContext.Activity.From.Id;

            userStates[userId] = new PostCreationState
            {
                Step = PostStep.WaitingForTopic
            };

            await turnContext.SendActivityAsync(MessageFactory.Text("✏️ *О чем будет пост?*\n\nНапишите тему поста (например: 'Как продвигать блог в Telegram')"), cancellationToken);
        }

        private async Task ShowMyPosts(ITurnContext<IMessageActivity> turnContext, CancellationToken cancellationToken)
        {
            var userId = turnContext.Activity.From.Id;

            if (!userPosts.ContainsKey(userId) || userPosts[userId].Count == 0)
            {
                await turnContext.SendActivityAsync(MessageFactory.Text("📭 У вас пока нет сохраненных постов. Создайте первый с помощью /create!"), cancellationToken);
                return;
            }

            var postsList = "📚 *Ваши посты:*\n\n";
            foreach (var post in userPosts[userId])
            {
                postsList += $"📌 *#{post.Id}* | {post.Tonality}\n";
                postsList += $"🗓️ {post.CreatedAt:dd.MM.yyyy HH:mm}\n";
                postsList += $"✏️ Тема: {post.Topic}\n\n";
            }
            postsList += "💡 Чтобы посмотреть полный текст поста, используйте /view {номер}";

            await turnContext.SendActivityAsync(MessageFactory.Text(postsList, postsList), cancellationToken);
        }

        // Функции генерации постов
        private string GenerateExpertPost(string topic)
        {
            return $@"📊 *ЭКСПЕРТНЫЙ ПОСТ*

*Заголовок:* Анализ эффективности: {topic}

*Основной текст:*
Согласно последним исследованиям, правильный подход к {topic} позволяет увеличить вовлеченность аудитории на 40-60%. 

Ключевые факторы успеха:
• Системный анализ целевой аудитории
• A/B тестирование форматов контента
• Мониторинг метрик в реальном времени

*Вывод:* Профессиональный подход к {topic} — это инвестиция в долгосрочный рост бренда.

*Хештеги:* #маркетинг #аналитика #экспертиза #ростбизнеса";
        }

        private string GenerateFriendlyPost(string topic)
        {
            return $@"😊 *ДРУЖЕСКИЙ ПОСТ*

*Заголовок:* Делюсь своим опытом: {topic} 💫

*Основной текст:*
Привет, друзья! 👋 Сегодня хочу поговорить о {topic}.

Знаете, я сам(а) долго искал(а) рабочие методы, и вот что понял(а):
✅ Не бойтесь пробовать новое
✅ Общайтесь со своей аудиторией как с друзьями
✅ Делитесь искренне — это ценят больше всего

А какой у вас опыт в {topic}? Делитесь в комментариях! 💬

*Хештеги:* #блог #сотворчество #полезное #развитие";
        }

        private string GenerateBoldPost(string topic)
        {
            return $@"🔥 *ДЕРЗКИЙ ПОСТ*

*Заголовок:* ХВАТИТ ОПРАВДЫВАТЬСЯ! Про {topic} без цензуры

*Основной текст:*
Слушай сюда. Весь этот {topic} — на самом деле просто про банальные вещи:

Ты боишься. Да-да, именно страх мешает тебе сделать первый шаг.

➡️ Хватит ждать идеального момента
➡️ Хватит сравнивать себя с "гуру" 
➡️ Хватит оправдываться "нет времени"

Начни ДЕЛАТЬ прямо сейчас. Или так и останешься в наблюдателях.

Осознал? Тогда действуй. 👇

*Хештеги:* #жестко #правдажизни #действуй #мотивация";
        }

        protected override async Task OnMembersAddedAsync(IList<ChannelAccount> membersAdded, ITurnContext<IConversationUpdateActivity> turnContext, CancellationToken cancellationToken)
        {
            var welcomeText = @"🤖 Привет! Я PR-помощник для создания постов в соцсетях!

Введите /start, чтобы начать работу!";

            foreach (var member in membersAdded)
            {
                if (member.Id != turnContext.Activity.Recipient.Id)
                {
                    await turnContext.SendActivityAsync(MessageFactory.Text(welcomeText, welcomeText), cancellationToken);
                }
            }
        }
    }

    // Вспомогательные классы
    public class UserPost
    {
        public int Id { get; set; }
        public string Topic { get; set; }
        public string Tonality { get; set; }
        public string Content { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public enum PostStep
    {
        WaitingForTopic,
        WaitingForTonality
    }

    public class PostCreationState
    {
        public PostStep Step { get; set; }
        public string Topic { get; set; }
    }
}